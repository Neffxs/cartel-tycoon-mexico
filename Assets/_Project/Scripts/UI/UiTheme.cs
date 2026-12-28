using UnityEngine;
using UnityEngine.UI;

namespace GameTycoon.UI
{
    /// <summary>
    /// Tema UI terpusat Cartel Tycoon modern (Sinaloa/perbatasan):
    /// Dark Obsidian #12151A, Slate Dark #1B2028, Warm Cartel Gold
    /// #D4A64A, Tactical Crimson #C94238, Emerald Teal #2E8B63.
    /// Sprite 9-slice prosedural (sudut membulat 8-14px ekuivalen,
    /// border tipis, bayangan halus) dibuat sekali di runtime —
    /// tanpa aset gambar, tanpa menanam apa pun ke scene.
    /// Semua helper idempoten: aman dipanggil ulang pada elemen
    /// yang sama (anak dekorasi memakai nama tetap).
    /// </summary>
    public static class UiTheme
    {
        public static readonly Color Obsidian =
            new Color(0.071f, 0.082f, 0.102f, 0.92f);      // #12151A
        public static readonly Color ObsidianSoft =
            new Color(0.071f, 0.082f, 0.102f, 0.88f);
        public static readonly Color Slate =
            new Color(0.106f, 0.125f, 0.157f, 0.95f);      // #1B2028
        public static readonly Color SlateLight =
            new Color(0.145f, 0.169f, 0.208f, 0.97f);
        public static readonly Color Gold =
            new Color(0.831f, 0.651f, 0.290f, 1f);         // #D4A64A
        public static readonly Color GoldSoft =
            new Color(0.831f, 0.651f, 0.290f, 0.55f);
        public static readonly Color Crimson =
            new Color(0.788f, 0.259f, 0.220f, 1f);         // #C94238
        public static readonly Color Emerald =
            new Color(0.180f, 0.545f, 0.388f, 1f);         // #2E8B63
        public static readonly Color Ink =
            new Color(0.949f, 0.933f, 0.882f, 1f);
        public static readonly Color InkMuted =
            new Color(0.741f, 0.729f, 0.694f, 1f);
        public static readonly Color Terracotta =
            new Color(0.784f, 0.365f, 0.227f, 1f);

        // -------------------------------------------------- sprite
        static Sprite _rounded, _frame, _roundedRect, _roundedRectFrame,
                      _track, _circle;
        static Sprite _gradientLeft, _gradientPanel;
        static Sprite _iconCoin, _iconCase, _iconStar, _iconCamera,
                      _iconLock, _iconShield;

        static Texture2D MakeTexture(int size,
            System.Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(size, size,
                TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var colors = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                colors[y * size + x] = pixel(
                    (x + 0.5f) / size, (y + 0.5f) / size);
            tex.SetPixels(colors);
            tex.Apply();
            return tex;
        }

        // Jarak bertanda ke rounded-rect di ruang uv 0..1.
        static float RoundedSdf(float u, float v, float radius)
        {
            float qx = Mathf.Abs(u - 0.5f) - (0.5f - radius);
            float qy = Mathf.Abs(v - 0.5f) - (0.5f - radius);
            float ax = Mathf.Max(qx, 0f), ay = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ax * ax + ay * ay) +
                   Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        static Sprite MakeSprite(Texture2D tex, float borderPx)
        {
            var sprite = Sprite.Create(tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect,
                new Vector4(borderPx, borderPx, borderPx, borderPx));
            sprite.name = "UiThemeSprite";
            return sprite;
        }

        /// <summary>Isian membulat 9-slice (putih, tint via Image).</summary>
        public static Sprite Rounded
        {
            get
            {
                if (_rounded == null)
                    _rounded = MakeSprite(MakeTexture(128, (u, v) =>
                    {
                        float d = RoundedSdf(u, v, 0.11f);
                        float a = Mathf.Clamp01(0.5f - d * 128f);
                        // Gradasi vertikal sangat halus.
                        float shade = 0.94f + 0.06f * v;
                        return new Color(shade, shade, shade, a);
                    }), 14f);
                return _rounded;
            }
        }

        /// <summary>Bingkai tipis membulat (tengah transparan).</summary>
        public static Sprite Frame
        {
            get
            {
                if (_frame == null)
                    _frame = MakeSprite(MakeTexture(128, (u, v) =>
                    {
                        float d = RoundedSdf(u, v, 0.11f);
                        float outer = Mathf.Clamp01(0.5f - d * 128f);
                        float inner = Mathf.Clamp01(
                            0.5f - (d + 0.016f) * 128f);
                        return new Color(1f, 1f, 1f,
                            Mathf.Clamp01(outer - inner));
                    }), 14f);
                return _frame;
            }
        }

        /// <summary>
        /// Rounded Rectangle 9-slice proporsional untuk badge/
        /// pill/tombol pendek: radius 10px, border 10px.
        /// Sprite pill lama (radius+border 62px) ditarik jadi
        /// oval gepeng pada elemen setinggi 24-46 unit.
        /// </summary>
        public static Sprite RoundedRect
        {
            get
            {
                if (_roundedRect == null)
                    _roundedRect = MakeSprite(MakeTexture(64, (u, v) =>
                    {
                        float d = RoundedSdf(u, v, 0.16f);
                        float a = Mathf.Clamp01(0.5f - d * 64f);
                        float shade = 0.94f + 0.06f * v;
                        return new Color(shade, shade, shade, a);
                    }), 10f);
                return _roundedRect;
            }
        }

        public static Sprite RoundedRectFrame
        {
            get
            {
                if (_roundedRectFrame == null)
                    _roundedRectFrame = MakeSprite(
                        MakeTexture(64, (u, v) =>
                    {
                        float d = RoundedSdf(u, v, 0.16f);
                        float outer = Mathf.Clamp01(0.5f - d * 64f);
                        float inner = Mathf.Clamp01(
                            0.5f - (d + 0.03f) * 64f);
                        return new Color(1f, 1f, 1f,
                            Mathf.Clamp01(outer - inner));
                    }), 10f);
                return _roundedRectFrame;
            }
        }

        /// <summary>
        /// Track/strip sangat tipis (slider, meter, garis aksen
        /// 4-8 unit): radius+border 3px agar ujung membulat
        /// proporsional, tidak oval gepeng.
        /// </summary>
        public static Sprite Track
        {
            get
            {
                if (_track == null)
                    _track = MakeSprite(MakeTexture(32, (u, v) =>
                    {
                        float d = RoundedSdf(u, v, 0.10f);
                        float a = Mathf.Clamp01(0.5f - d * 32f);
                        return new Color(1f, 1f, 1f, a);
                    }), 3f);
                return _track;
            }
        }

        /// <summary>Alias lama: kini RoundedRect proporsional.</summary>
        public static Sprite Pill => RoundedRect;
        public static Sprite PillFrame => RoundedRectFrame;

        public static Sprite Circle
        {
            get
            {
                if (_circle == null)
                    _circle = MakeSprite(MakeTexture(128, (u, v) =>
                    {
                        float dx = u - 0.5f, dy = v - 0.5f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(
                            (0.485f - d) * 128f);
                        return new Color(1f, 1f, 1f, a);
                    }), 0f);
                return _circle;
            }
        }

        /// <summary>Gradasi editorial kiri: pekat di kiri,
        /// memudar mulus ke transparan di kanan (Main Menu).</summary>
        public static Sprite GradientLeft
        {
            get
            {
                if (_gradientLeft == null)
                {
                    var tex = MakeTexture(256, (u, v) =>
                    {
                        float fade = Mathf.Clamp01(1f - u);
                        fade = fade * fade * (3f - 2f * fade);
                        float shade = 0.90f + 0.10f * v;
                        return new Color(shade, shade, shade,
                            fade);
                    });
                    _gradientLeft = Sprite.Create(tex,
                        new Rect(0f, 0f, 256f, 256f),
                        new Vector2(0.5f, 0.5f), 100f);
                }
                return _gradientLeft;
            }
        }

        /// <summary>Gradasi panel vertikal halus.</summary>
        public static Sprite GradientPanel
        {
            get
            {
                if (_gradientPanel == null)
                {
                    var tex = MakeTexture(128, (u, v) =>
                    {
                        float d = RoundedSdf(u, v, 0.10f);
                        float a = Mathf.Clamp01(0.5f - d * 128f);
                        float shade = 0.88f + 0.12f * v;
                        return new Color(shade, shade, shade, a);
                    });
                    _gradientPanel = MakeSprite(tex, 16f);
                }
                return _gradientPanel;
            }
        }

        // -------------------------------------------------- ikon
        static Sprite IconSprite(ref Sprite slot,
            System.Func<float, float, float> alpha)
        {
            if (slot == null)
                slot = MakeSprite(MakeTexture(96, (u, v) =>
                    new Color(1f, 1f, 1f,
                        Mathf.Clamp01(alpha(u, v)))), 0f);
            return slot;
        }

        static float Box(float u, float v, float x0, float x1,
                         float y0, float y1, float soft = 0.02f)
        {
            float dx = Mathf.Max(x0 - u, u - x1);
            float dy = Mathf.Max(y0 - v, v - y1);
            return Mathf.Clamp01(0.5f -
                Mathf.Max(dx, dy) / soft);
        }

        static float Disc(float u, float v, float cx, float cy,
                          float r, float soft = 0.02f)
        {
            float dx = u - cx, dy = v - cy;
            return Mathf.Clamp01(0.5f -
                (Mathf.Sqrt(dx * dx + dy * dy) - r) / soft);
        }

        /// <summary>Koin uang bersih.</summary>
        public static Sprite IconCoin => IconSprite(ref _iconCoin,
            (u, v) => Disc(u, v, 0.5f, 0.5f, 0.42f) *
                      (1f - 0.55f * Disc(u, v, 0.5f, 0.5f, 0.30f)));

        /// <summary>Koper uang kotor.</summary>
        public static Sprite IconCase => IconSprite(ref _iconCase,
            (u, v) => Mathf.Max(
                Box(u, v, 0.10f, 0.90f, 0.22f, 0.68f),
                Box(u, v, 0.36f, 0.64f, 0.68f, 0.84f) *
                (1f - Box(u, v, 0.43f, 0.57f, 0.68f, 0.77f))) *
                (1f - 0.7f * Box(u, v, 0.10f, 0.90f,
                                  0.43f, 0.49f)));

        /// <summary>Bintang taktis (teror).</summary>
        public static Sprite IconStar => IconSprite(ref _iconStar,
            (u, v) =>
            {
                float dx = u - 0.5f, dy = v - 0.52f;
                float ang = Mathf.Atan2(dy, dx);
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float star = 0.30f + 0.16f *
                    Mathf.Cos(5f * (ang - Mathf.PI / 2f));
                return Mathf.Clamp01(0.5f - (r - star) / 0.03f);
            });

        /// <summary>Kamera foto.</summary>
        public static Sprite IconCamera => IconSprite(
            ref _iconCamera, (u, v) =>
                Mathf.Max(Box(u, v, 0.08f, 0.92f, 0.24f, 0.72f),
                          Box(u, v, 0.34f, 0.58f, 0.72f, 0.84f)) *
                (1f - 0.75f * Disc(u, v, 0.5f, 0.48f, 0.17f)));

        /// <summary>Gembok terkunci.</summary>
        public static Sprite IconLock => IconSprite(ref _iconLock,
            (u, v) =>
            {
                float body = Box(u, v, 0.24f, 0.76f, 0.14f, 0.56f);
                float dx = u - 0.5f, dy = v - 0.56f;
                float ring = Mathf.Sqrt(dx * dx + dy * dy);
                float shackle = Mathf.Clamp01(0.5f -
                    Mathf.Abs(ring - 0.20f) / 0.045f) *
                    (v > 0.52f ? 1f : 0f);
                float hole = Disc(u, v, 0.5f, 0.36f, 0.07f);
                return Mathf.Max(body * (1f - 0.8f * hole),
                                 shackle);
            });

        /// <summary>Perisai heat/keamanan.</summary>
        public static Sprite IconShield => IconSprite(
            ref _iconShield, (u, v) =>
            {
                float half = 0.34f * Mathf.Clamp01(
                    (v - 0.08f) / 0.55f) + 0.02f;
                if (v > 0.62f) half = 0.36f;
                return Box(u, v, 0.5f - half, 0.5f + half,
                           0.10f, 0.90f);
            });

        // -------------------------------------------------- terapkan
        static Transform EnsureChild(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing;
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Image));
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static void StretchChild(Transform child, Vector2 offsetMin,
                                 Vector2 offsetMax)
        {
            var rt = (RectTransform)child;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var img = child.GetComponent<Image>();
            img.raycastTarget = false;
        }

        /// <summary>
        /// Panel/kartu: isian membulat + bingkai tipis + bayangan
        /// halus. Bayangan & bingkai adalah anak dekorasi
        /// (raycast mati), disisipkan paling belakang/paling depan
        /// di antara anak dekorasi saja — teks existing tetap di
        /// atas bingkai karena bingkai ditaruh tepat setelah
        /// bayangan bila teks sudah ada... kecuali caller memakai
        /// BringDecorToFront. Untuk tombol, bingkai di depan teks
        /// pun tidak masalah (tengah transparan).
        /// </summary>
        public static void StylePanel(GameObject go, Color fill,
            Color border, bool pill = false, bool shadow = true)
        {
            if (go == null) return;
            var img = go.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = pill ? RoundedRect : Rounded;
                img.type = Image.Type.Sliced;
                img.color = fill;
            }
            if (shadow)
            {
                var sh = EnsureChild(go.transform, "TemaBayangan");
                StretchChild(sh, new Vector2(2f, -6f),
                             new Vector2(2f, -2f));
                var shImg = sh.GetComponent<Image>();
                shImg.sprite = pill ? RoundedRect : Rounded;
                shImg.type = Image.Type.Sliced;
                shImg.color = new Color(0f, 0f, 0f, 0.35f);
                sh.SetAsFirstSibling();
            }
            var fr = EnsureChild(go.transform, "TemaBingkai");
            StretchChild(fr, Vector2.zero, Vector2.zero);
            var frImg = fr.GetComponent<Image>();
            frImg.sprite = pill ? RoundedRectFrame : Frame;
            frImg.type = Image.Type.Sliced;
            frImg.color = border;
            fr.SetAsLastSibling();
        }

        /// <summary>
        /// Tombol sleek: isian slate/obsidian, bingkai emas tipis,
        /// highlight tekan (pressed lebih terang + aksen),
        /// disabled redup. onClick tidak disentuh.
        /// </summary>
        public static void StyleButton(Button button, Color fill,
            Color border, bool pill = false)
        {
            if (button == null) return;
            StylePanel(button.gameObject, fill, border, pill);
            var img = button.GetComponent<Image>();
            if (img != null) button.targetGraphic = img;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor =
                new Color(1.18f, 1.14f, 1.05f, 1f);
            colors.pressedColor =
                new Color(1.45f, 1.28f, 0.92f, 1f);
            colors.selectedColor =
                new Color(1.18f, 1.14f, 1.05f, 1f);
            colors.disabledColor =
                new Color(0.55f, 0.55f, 0.55f, 0.75f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
        }

        /// <summary>Garis aksen tipis di sisi kiri elemen.</summary>
        public static void AccentBar(GameObject go, Color accent,
                                     float width = 6f)
        {
            if (go == null) return;
            var bar = EnsureChild(go.transform, "TemaAksenKiri");
            var rt = (RectTransform)bar;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(9f, 0f);
            rt.sizeDelta = new Vector2(width, -18f);
            var img = bar.GetComponent<Image>();
            img.sprite = Track;
            img.type = Image.Type.Sliced;
            img.color = accent;
            img.raycastTarget = false;
            bar.SetAsLastSibling();
        }

        /// <summary>Strip aksen kategori di tepi atas kartu.</summary>
        public static void TopStrip(GameObject go, Color accent,
                                    float height = 7f)
        {
            if (go == null) return;
            var bar = EnsureChild(go.transform, "TemaStripAtas");
            var rt = (RectTransform)bar;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -6f);
            rt.sizeDelta = new Vector2(-20f, height);
            var img = bar.GetComponent<Image>();
            img.sprite = Track;
            img.type = Image.Type.Sliced;
            img.color = accent;
            img.raycastTarget = false;
            bar.SetAsLastSibling();
        }

        /// <summary>Ikon kecil dekorasi di dalam elemen.</summary>
        public static Image AddIcon(Transform parent, string name,
            Sprite sprite, Color color, Vector2 anchor,
            Vector2 pos, Vector2 size)
        {
            var icon = EnsureChild(parent, name);
            var rt = (RectTransform)icon;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = icon.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Pill status kecil berisi teks.</summary>
        public static Text AddPill(Transform parent, string name,
            string label, Color fill, Color border, Color ink,
            int fontSize, Vector2 anchor, Vector2 pivot,
            Vector2 pos, Vector2 size)
        {
            var pill = EnsureChild(parent, name);
            var rt = (RectTransform)pill;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            StylePanel(pill.gameObject, fill, border,
                       pill: true, shadow: false);
            var textGo = pill.Find("Label");
            Text text;
            if (textGo == null)
            {
                var go = new GameObject("Label",
                    typeof(RectTransform), typeof(Text));
                go.transform.SetParent(pill, false);
                text = go.GetComponent<Text>();
                text.font = Resources.GetBuiltinResource<Font>(
                    "LegacyRuntime.ttf");
                text.fontStyle = FontStyle.Bold;
                text.alignment = TextAnchor.MiddleCenter;
                text.raycastTarget = false;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 11;
            }
            else text = textGo.GetComponent<Text>();
            text.text = label;
            text.fontSize = fontSize;
            text.resizeTextMaxSize = fontSize;
            text.color = ink;
            var trt = text.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(6f, 1f);
            trt.offsetMax = new Vector2(-6f, -1f);
            text.transform.SetAsLastSibling();
            return text;
        }

        /// <summary>
        /// Rona kategori dilembutkan ke slate: identitas warna
        /// tetap terbaca sebagai aksen, bukan balok mencolok.
        /// </summary>
        public static Color MutedAccent(Color original)
        {
            float max = Mathf.Max(original.r,
                        Mathf.Max(original.g, original.b));
            if (max <= 0.01f) return Gold;
            var hue = new Color(original.r / max,
                                original.g / max,
                                original.b / max, 1f);
            return Color.Lerp(hue, Gold, 0.18f);
        }
    }
}
