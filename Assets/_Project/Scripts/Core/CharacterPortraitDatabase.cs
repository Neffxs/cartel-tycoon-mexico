using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>
    /// Slot potret karakter Capo &amp; Letnan. Gambar .png asli
    /// dimuat dari folder Assets/_Project/Art/Portraits/ (di
    /// build Android folder itu ikut terpaket lewat salinan
    /// Resources/Portraits yang disinkronkan editor; di Editor
    /// file .png langsung dibaca dari disk sehingga tinggal
    /// drop file lalu Play). Kunci pencarian berurutan:
    ///   1. ID karakter  (mis. marco.png, capo.png)
    ///   2. Archetype    (cultivation/chemistry/smuggling/
    ///                    finance/sicario/consigliere.png)
    /// Bila .png belum ada, dipakai siluet poster gelap
    /// berkarakter prosedural (bukan wajah kotak polos):
    /// latar gradasi warna archetype, siluet kepala-bahu,
    /// aksen topi/kacamata per archetype, bingkai emas tipis.
    /// </summary>
    public static class CharacterPortraitDatabase
    {
        public const string PortraitFolder =
            "Assets/_Project/Art/Portraits";

        /// <summary>Archetype resmi slot potret.</summary>
        public static readonly string[] Archetypes =
        {
            "cultivation", "chemistry", "smuggling",
            "finance", "sicario", "consigliere",
            "engineer", "logistician",
        };

        /// <summary>
        /// Pemetaan ID letnan/Capo -> archetype. Capo awal
        /// memakai archetype consigliere bila capo.png kosong.
        /// </summary>
        static readonly Dictionary<string, string> IdArchetype =
            new Dictionary<string, string>
            {
                { "capo", "consigliere" },
                { "marco", "sicario" },       // Enforcer
                { "lucia", "chemistry" },     // Chemist
                { "ernesto", "finance" },     // Accountant
                { "rosa", "cultivation" },    // Agronomist
                { "diego", "logistician" },   // Logistician
                { "carmen", "smuggling" },    // Smuggler
                { "javier", "consigliere" },  // Lawyer
                { "valeria", "engineer" },    // Engineer
            };

        /// <summary>ID cerita -> nama file potret.</summary>
        static readonly Dictionary<string, string> IdFile =
            new Dictionary<string, string>
            {
                { "alejandro", "capo" },
            };

        /// <summary>Archetype -> file potret perwakilan.</summary>
        static readonly Dictionary<string, string>
            ArchetypeFile = new Dictionary<string, string>
            {
                { "cultivation", "rosa" },
                { "chemistry", "lucia" },
                { "smuggling", "carmen" },
                { "finance", "ernesto" },
                { "sicario", "marco" },
                { "consigliere", "javier" },
                { "engineer", "valeria" },
                { "logistician", "diego" },
            };

        static readonly Dictionary<string, Sprite> Cache =
            new Dictionary<string, Sprite>();
        static bool _loggedMissing;

        public static string ArchetypeOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return "consigliere";
            string key = id.ToLowerInvariant();
            if (System.Array.IndexOf(Archetypes, key) >= 0)
                return key;
            return IdArchetype.TryGetValue(key, out string a)
                ? a : "consigliere";
        }

        /// <summary>
        /// Daftar nama file .png yang siap diisi di folder
        /// Portraits (ID karakter + archetype).
        /// </summary>
        public static string[] ExpectedFileNames()
        {
            var names = new List<string> { "capo.png" };
            foreach (var def in LieutenantSystem.Definitions)
                names.Add(def.id + ".png");
            foreach (string a in Archetypes)
                names.Add(a + ".png");
            return names.ToArray();
        }

        /// <summary>
        /// Sprite potret untuk ID/archetype: .png asli bila ada,
        /// selain itu siluet poster gelap prosedural.
        /// </summary>
        public static Sprite GetPortrait(string idOrArchetype)
        {
            string key = (idOrArchetype ?? "capo")
                .ToLowerInvariant();
            if (Cache.TryGetValue(key, out Sprite cached) &&
                cached != null)
                return cached;
            Sprite sprite = LoadPng(key) ??
                            (IdFile.TryGetValue(key, out string f)
                                ? LoadPng(f) : null) ??
                            (ArchetypeFile.TryGetValue(
                                ArchetypeOf(key), out string rep)
                                ? LoadPng(rep) : null) ??
                            LoadPng(ArchetypeOf(key)) ??
                            SilhouettePoster(ArchetypeOf(key), key);
            Cache[key] = sprite;
            return sprite;
        }

        /// <summary>True bila .png asli untuk kunci ini ada.</summary>
        public static bool HasPng(string idOrArchetype)
        {
            string key = (idOrArchetype ?? "")
                .ToLowerInvariant();
            return LoadPng(key) != null ||
                   LoadPng(ArchetypeOf(key)) != null;
        }

        /// <summary>
        /// Potret .png asli hanya untuk ID ini (atau aliasnya,
        /// mis. alejandro -> capo.png). False bila tidak ada,
        /// agar karakter tanpa gambar memakai fallback sendiri
        /// dan tidak meminjam wajah archetype lain.
        /// </summary>
        public static bool TryGetPngPortrait(string id,
                                             out Sprite sprite)
        {
            string key = (id ?? "").ToLowerInvariant();
            sprite = LoadPng(key) ??
                     (IdFile.TryGetValue(key, out string f)
                         ? LoadPng(f) : null);
            return sprite != null;
        }

        static Sprite LoadPng(string key)
        {
            // 1) Build: salinan Resources/Portraits/<key>.png
            //    (disinkronkan dari Art/Portraits oleh editor).
            var tex = Resources.Load<Texture2D>("Portraits/" + key);
            if (tex != null) return ToSprite(tex);
#if UNITY_EDITOR
            // 2) Editor: baca langsung .png dari folder Art agar
            //    drop-file langsung terlihat tanpa impor ulang.
            string path = Path.Combine(
                Application.dataPath, "_Project/Art/Portraits",
                key + ".png");
            if (File.Exists(path))
            {
                var disk = new Texture2D(2, 2,
                    TextureFormat.RGBA32, false);
                if (disk.LoadImage(File.ReadAllBytes(path)))
                {
                    disk.name = "PotretPng_" + key;
                    return ToSprite(disk);
                }
            }
#endif
            if (!_loggedMissing)
            {
                _loggedMissing = true;
                Debug.Log("PORTRAIT_DB folder=" + PortraitFolder +
                          " siap diisi: " +
                          string.Join(", ", ExpectedFileNames()));
            }
            return null;
        }

        static Sprite ToSprite(Texture2D tex) =>
            Sprite.Create(tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), 100f);

        // -------------------------------------- siluet poster
        /// <summary>
        /// Siluet poster gelap berkarakter per archetype:
        /// gradasi latar, lingkaran halo, siluet kepala-bahu
        /// hitam pekat, aksen khas (topi koboi cultivation,
        /// kacamata chemistry, topi cap smuggling, dasi
        /// finance/consigliere, kacamata hitam sicario).
        /// </summary>
        static Sprite SilhouettePoster(string archetype, string key)
        {
            const int S = 192;
            Color bg = archetype switch
            {
                "cultivation" => new Color(0.16f, 0.30f, 0.14f),
                "chemistry" => new Color(0.08f, 0.30f, 0.32f),
                "smuggling" => new Color(0.36f, 0.22f, 0.08f),
                "finance" => new Color(0.10f, 0.18f, 0.36f),
                "sicario" => new Color(0.38f, 0.10f, 0.10f),
                _ => new Color(0.20f, 0.18f, 0.24f),
            };
            var ink = new Color(0.045f, 0.045f, 0.055f);
            var gold = new Color(0.83f, 0.65f, 0.29f);
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            { name = "SiluetPoster_" + key };
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float v = y / (float)S;
                Color c = Color.Lerp(bg * 0.45f, bg * 1.25f, v);
                float dx = x - S * 0.5f;
                // Halo lingkaran di belakang kepala.
                float halo = Mathf.Sqrt(dx * dx +
                    (y - S * 0.60f) * (y - S * 0.60f));
                if (halo < S * 0.34f)
                    c = Color.Lerp(c, gold * 0.55f, 0.35f);
                if (Mathf.Abs(halo - S * 0.34f) < 1.6f)
                    c = gold;
                // Bahu/jas siluet.
                float shoulderHalf = S * (0.20f + (0.34f - v) * 0.55f);
                if (v < 0.34f && Mathf.Abs(dx) < shoulderHalf)
                    c = ink;
                // Kerah kemeja terang + dasi archetype formal.
                if (v < 0.30f && Mathf.Abs(dx) < S * 0.045f)
                    c = new Color(0.88f, 0.85f, 0.78f);
                if ((archetype == "finance" ||
                     archetype == "consigliere") &&
                    v < 0.26f && Mathf.Abs(dx) < S * 0.018f)
                    c = new Color(0.55f, 0.10f, 0.12f);
                // Leher + kepala siluet.
                if (v >= 0.30f && v < 0.42f &&
                    Mathf.Abs(dx) < S * 0.055f)
                    c = ink;
                float head = Mathf.Sqrt(dx * dx / 1.18f +
                    (y - S * 0.60f) * (y - S * 0.60f));
                if (head < S * 0.155f) c = ink;
                // Rambut panjang sisi (chemistry/cultivation).
                if ((archetype == "chemistry" ||
                     archetype == "cultivation") &&
                    v > 0.36f && v < 0.72f &&
                    Mathf.Abs(dx) > S * 0.115f &&
                    Mathf.Abs(dx) < S * 0.165f)
                    c = ink;
                // Aksen khas archetype.
                switch (archetype)
                {
                    case "cultivation": // topi koboi lebar
                        if (v > 0.705f && v < 0.735f &&
                            Mathf.Abs(dx) < S * 0.24f) c = ink;
                        if (v >= 0.735f && v < 0.82f &&
                            Mathf.Abs(dx) < S * 0.115f) c = ink;
                        break;
                    case "smuggling": // topi cap + brim depan
                        if (v > 0.70f && v < 0.79f &&
                            Mathf.Abs(dx) < S * 0.14f) c = ink;
                        if (v > 0.685f && v < 0.71f && dx > 0f &&
                            dx < S * 0.23f) c = ink;
                        break;
                    case "sicario": // kacamata hitam emas tipis
                        if (v > 0.595f && v < 0.635f &&
                            Mathf.Abs(dx) < S * 0.115f)
                            c = new Color(0.02f, 0.02f, 0.03f);
                        if (Mathf.Abs(v - 0.635f) < 0.004f &&
                            Mathf.Abs(dx) < S * 0.115f) c = gold;
                        break;
                    case "chemistry": // kacamata bulat terang
                        float eyeL = Mathf.Sqrt(
                            (x - S * 0.44f) * (x - S * 0.44f) +
                            (y - S * 0.615f) * (y - S * 0.615f));
                        float eyeR = Mathf.Sqrt(
                            (x - S * 0.56f) * (x - S * 0.56f) +
                            (y - S * 0.615f) * (y - S * 0.615f));
                        if (Mathf.Abs(eyeL - S * 0.045f) < 1.8f ||
                            Mathf.Abs(eyeR - S * 0.045f) < 1.8f)
                            c = new Color(0.85f, 0.88f, 0.86f);
                        break;
                }
                // Bingkai emas tipis poster.
                if (x < 3 || y < 3 || x >= S - 3 || y >= S - 3)
                    c = gold * 0.9f;
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return ToSprite(tex);
        }
    }
}
