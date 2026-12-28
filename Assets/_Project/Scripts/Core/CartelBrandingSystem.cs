using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 42: Kustomisasi Nama, Bendera &amp; Warna Armada
    /// Kartel. Pemain mengetik nama kartelnya sendiri, memilih
    /// 1 dari 12 emblem, dan memilih warna primer + sekunder
    /// tim lewat popup CartelBrandingUI. Warna langsung mewarnai
    /// (tint) banner/papan nama markas, semua truk &amp; van
    /// kurir, pesawat/helikopter, dan kapal penyelundupan —
    /// termasuk armada yang baru spawn sesudahnya (scan ulang
    /// berkala di Tick).
    ///
    /// Prefab &amp; material asli TIDAK diubah: tint memakai
    /// MaterialPropertyBlock per-renderer (bodi = warna primer,
    /// aksen kecil = warna sekunder; roda, lampu, muatan, wake,
    /// baling-baling, dan label dilewati), jadi bisa dilepas
    /// bersih kapan pun. Skin kendaraan Tahap 35 yang sedang
    /// terpasang tetap dihormati: selama skin aktif, truk tidak
    /// di-tint branding. Banner markas adalah objek tambahan
    /// (papan nama + emblem + dua banner vertikal) yang menempel
    /// di markas (bangunan terpasang level tertinggi, seri:
    /// Laundromat — sama seperti definisi markas Tahap 35).
    ///
    /// Branding disimpan di file JSON tersendiri
    /// (cartel_tycoon_branding.json, bisa diatur dari Main Menu
    /// sebelum game mulai) DAN ikut save game SaveLoadManager;
    /// load save memulihkan branding dari save itu.
    /// </summary>
    public class CartelBrandingSystem : MonoBehaviour
    {
        public static CartelBrandingSystem Instance { get; private set; }

        public const string BrandingFileName =
            "cartel_tycoon_branding.json";
        public const string DefaultName = "Kartel Valle Verde";
        public const int MaxNameLength = 24;
        public const int EmblemCount = 12;

        public static string BrandingPath => Path.Combine(
            Application.persistentDataPath, BrandingFileName);

        public static readonly string[] EmblemNames =
        {
            "Tengkorak", "Mahkota", "Bintang", "Ular",
            "Api", "Matahari", "Bulan Sabit", "Perisai",
            "Petir", "Mawar", "Sayap", "Berlian",
        };

        public static readonly string[] ColorNames =
        {
            "Merah Darah", "Oranye Api", "Emas", "Hijau Zamrud",
            "Teal", "Biru Laut", "Ungu", "Magenta",
            "Hitam Arang", "Putih Tulang", "Coklat Kulit",
            "Abu Baja",
        };

        public static readonly Color[] Palette =
        {
            new Color(0.72f, 0.10f, 0.12f), // Merah Darah
            new Color(0.92f, 0.42f, 0.08f), // Oranye Api
            new Color(0.95f, 0.72f, 0.16f), // Emas
            new Color(0.08f, 0.55f, 0.28f), // Hijau Zamrud
            new Color(0.05f, 0.58f, 0.60f), // Teal
            new Color(0.10f, 0.32f, 0.78f), // Biru Laut
            new Color(0.45f, 0.16f, 0.72f), // Ungu
            new Color(0.85f, 0.16f, 0.55f), // Magenta
            new Color(0.10f, 0.10f, 0.12f), // Hitam Arang
            new Color(0.94f, 0.91f, 0.84f), // Putih Tulang
            new Color(0.45f, 0.28f, 0.14f), // Coklat Kulit
            new Color(0.45f, 0.50f, 0.56f), // Abu Baja
        };

        [Serializable]
        public class BrandingData
        {
            public string cartelName = DefaultName;
            public int emblemIndex;
            public int primaryIndex;
            public int secondaryIndex = 2;
        }

        public string CartelName { get; private set; } = DefaultName;
        public int EmblemIndex { get; private set; }
        public int PrimaryIndex { get; private set; }
        public int SecondaryIndex { get; private set; } = 2;
        public Color PrimaryColor => Palette[PrimaryIndex];
        public Color SecondaryColor => Palette[SecondaryIndex];
        public string EmblemName => EmblemNames[EmblemIndex];
        public string LastMessage { get; private set; } = "";

        public int TintedTruckRenderers { get; private set; }
        public int TintedAircraftRenderers { get; private set; }
        public int TintedBoatRenderers { get; private set; }
        public bool BannerVisible =>
            _bannerRoot != null && _bannerRoot.activeInHierarchy;
        public string HeadquartersName =>
            _bannerHeadquarters != null
                ? _bannerHeadquarters.buildingName : "";

        public event Action OnBrandingChanged;

        bool _initialized;
        float _rescanTimer;
        readonly HashSet<Renderer> _tinted = new HashSet<Renderer>();
        MaterialPropertyBlock _block;
        Material _primaryMat;
        Material _secondaryMat;
        Material _emblemMat;
        GameObject _bannerRoot;
        BuildingBase _bannerHeadquarters;
        string _bannerSignature = "";

        static readonly Texture2D[] EmblemTextures =
            new Texture2D[EmblemCount];
        static readonly Sprite[] EmblemSprites =
            new Sprite[EmblemCount];

        void Awake() => Init();

        /// <summary>Muat branding tersimpan + terapkan ke armada.</summary>
        public void Init()
        {
            Instance = this;
            if (!_initialized)
            {
                _initialized = true;
                LoadBrandingFile();
            }
            RefreshBranding();
        }

        void OnDestroy()
        {
            ClearTints();
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Scan ulang berkala: armada yang baru spawn (truk,
        /// pesawat rute baru, kapal rute baru) dan markas yang
        /// berganti ikut terwarnai tanpa pemain membuka popup.
        /// </summary>
        public void Tick(float deltaTime)
        {
            _rescanTimer -= deltaTime;
            if (_rescanTimer > 0f) return;
            _rescanTimer = 0.75f;
            RefreshBranding();
        }

        // ------------------------------------------------ pilihan
        /// <summary>Ganti nama kartel (1-24 karakter, dirapikan).</summary>
        public bool SetName(string name)
        {
            string clean = SanitizeName(name);
            if (clean.Length == 0) return false;
            if (clean == CartelName) return true;
            CartelName = clean;
            Announce("Nama kartel kini: " + CartelName);
            PersistAndRefresh();
            return true;
        }

        public bool SetEmblem(int index)
        {
            if (index < 0 || index >= EmblemCount) return false;
            EmblemIndex = index;
            Announce("Emblem kartel: " + EmblemName);
            PersistAndRefresh();
            return true;
        }

        public bool SetPrimaryColor(int index)
        {
            if (index < 0 || index >= Palette.Length) return false;
            PrimaryIndex = index;
            Announce("Warna utama armada: " + ColorNames[index]);
            PersistAndRefresh();
            return true;
        }

        public bool SetSecondaryColor(int index)
        {
            if (index < 0 || index >= Palette.Length) return false;
            SecondaryIndex = index;
            Announce("Warna sekunder armada: " + ColorNames[index]);
            PersistAndRefresh();
            return true;
        }

        /// <summary>Tukar warna primer &amp; sekunder.</summary>
        public void SwapColors()
        {
            int tmp = PrimaryIndex;
            PrimaryIndex = SecondaryIndex;
            SecondaryIndex = tmp;
            Announce("Warna ditukar: utama " +
                     ColorNames[PrimaryIndex] + ", sekunder " +
                     ColorNames[SecondaryIndex]);
            PersistAndRefresh();
        }

        /// <summary>Kembali ke branding bawaan.</summary>
        public void ResetBranding()
        {
            CartelName = DefaultName;
            EmblemIndex = 0;
            PrimaryIndex = 0;
            SecondaryIndex = 2;
            Announce("Branding kembali ke bawaan.");
            PersistAndRefresh();
        }

        /// <summary>Pulihkan dari save game (tanpa pengumuman).</summary>
        public void RestoreState(string name, int emblem,
                                 int primary, int secondary)
        {
            string clean = SanitizeName(name);
            CartelName = clean.Length > 0 ? clean : DefaultName;
            EmblemIndex = Mathf.Clamp(emblem, 0, EmblemCount - 1);
            PrimaryIndex = Mathf.Clamp(primary, 0,
                                       Palette.Length - 1);
            SecondaryIndex = Mathf.Clamp(secondary, 0,
                                         Palette.Length - 1);
            SaveBrandingFile();
            RefreshBranding();
            OnBrandingChanged?.Invoke();
        }

        public static string SanitizeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var sb = new System.Text.StringBuilder();
            bool lastSpace = true; // buang spasi di awal
            foreach (char c in name.Trim())
            {
                if (char.IsControl(c)) continue;
                if (c == ' ')
                {
                    if (lastSpace) continue;
                    lastSpace = true;
                }
                else lastSpace = false;
                sb.Append(c);
                if (sb.Length >= MaxNameLength) break;
            }
            return sb.ToString().Trim();
        }

        void Announce(string message)
        {
            LastMessage = message;
            Debug.Log("TAHAP42_BRANDING " + message +
                      " nama=" + CartelName +
                      " emblem=" + EmblemName +
                      " utama=" + ColorNames[PrimaryIndex] +
                      " sekunder=" + ColorNames[SecondaryIndex]);
        }

        void PersistAndRefresh()
        {
            SaveBrandingFile();
            RefreshBranding();
            OnBrandingChanged?.Invoke();
        }

        // -------------------------------------------------- file
        public void SaveBrandingFile()
        {
            try
            {
                File.WriteAllText(BrandingPath, JsonUtility.ToJson(
                    new BrandingData
                    {
                        cartelName = CartelName,
                        emblemIndex = EmblemIndex,
                        primaryIndex = PrimaryIndex,
                        secondaryIndex = SecondaryIndex,
                    }, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("TAHAP42 simpan branding: " +
                                 e.Message);
            }
        }

        public void LoadBrandingFile()
        {
            var data = PeekBranding();
            if (data == null) return;
            string clean = SanitizeName(data.cartelName);
            if (clean.Length > 0) CartelName = clean;
            EmblemIndex = Mathf.Clamp(data.emblemIndex, 0,
                                      EmblemCount - 1);
            PrimaryIndex = Mathf.Clamp(data.primaryIndex, 0,
                                       Palette.Length - 1);
            SecondaryIndex = Mathf.Clamp(data.secondaryIndex, 0,
                                         Palette.Length - 1);
        }

        /// <summary>Baca branding tanpa instance (Main Menu).</summary>
        public static BrandingData PeekBranding()
        {
            try
            {
                if (!File.Exists(BrandingPath)) return null;
                return JsonUtility.FromJson<BrandingData>(
                    File.ReadAllText(BrandingPath));
            }
            catch { return null; }
        }

        // ------------------------------------------- tint armada
        /// <summary>
        /// Terapkan warna tim ke banner markas + truk/van +
        /// pesawat/helikopter + kapal yang ada sekarang.
        /// Aman dipanggil berulang.
        /// </summary>
        public void RefreshBranding()
        {
            var wanted = new HashSet<Renderer>();
            TintedTruckRenderers = 0;
            TintedAircraftRenderers = 0;
            TintedBoatRenderers = 0;

            // Skin kendaraan Tahap 35 menang atas tint truk.
            var achievements = AchievementManager.Instance;
            bool vehicleSkinActive = achievements != null &&
                achievements.VehicleSkin != SkinKind.None;
            if (!vehicleSkinActive)
            {
                var fleet = FindFirstObjectByType<CourierFleet>();
                if (fleet != null)
                {
                    fleet.EnsureSpawned();
                    foreach (var c in fleet.Couriers)
                        if (c != null)
                            TintedTruckRenderers += TintRoot(
                                c.transform, wanted);
                    foreach (var v in fleet.Vans)
                        if (v != null)
                            TintedTruckRenderers += TintRoot(
                                v.transform, wanted);
                }
            }
            foreach (var aircraft in
                     FindObjectsByType<Aircraft>(
                         FindObjectsSortMode.None))
                if (aircraft != null &&
                    aircraft.gameObject.activeInHierarchy)
                    TintedAircraftRenderers += TintRoot(
                        aircraft.transform, wanted);
            foreach (var vessel in
                     FindObjectsByType<SeaVessel>(
                         FindObjectsSortMode.None))
                if (vessel != null &&
                    vessel.gameObject.activeInHierarchy)
                    TintedBoatRenderers += TintRoot(
                        vessel.transform, wanted);

            // Lepas tint dari renderer yang sudah tidak termasuk
            // (armada hilang / skin Tahap 35 baru dipasang).
            foreach (var r in new List<Renderer>(_tinted))
                if (r == null || !wanted.Contains(r))
                {
                    if (r != null) r.SetPropertyBlock(null);
                    _tinted.Remove(r);
                }
            foreach (var r in wanted) _tinted.Add(r);

            RefreshBanner();
        }

        void ClearTints()
        {
            foreach (var r in _tinted)
                if (r != null) r.SetPropertyBlock(null);
            _tinted.Clear();
        }

        /// <summary>
        /// Tint satu kendaraan: renderer terbesar (bodi) warna
        /// primer, aksen yang jauh lebih kecil warna sekunder.
        /// Kecerahan asli material dipertahankan sebagai faktor
        /// agar detail gelap/terang model tetap terbaca.
        /// </summary>
        int TintRoot(Transform root, HashSet<Renderer> wanted)
        {
            var renderers = new List<Renderer>();
            float largest = 0f;
            foreach (var r in root.GetComponentsInChildren
                         <Renderer>(true))
            {
                if (!IsPaintable(r)) continue;
                renderers.Add(r);
                largest = Mathf.Max(largest, BoundsVolume(r));
            }
            if (_block == null)
                _block = new MaterialPropertyBlock();
            int count = 0;
            foreach (var r in renderers)
            {
                bool accent = largest > 0f &&
                              BoundsVolume(r) < largest * 0.18f;
                Color team = accent ? SecondaryColor : PrimaryColor;
                Color original = OriginalColor(r);
                float lum = 0.299f * original.r +
                            0.587f * original.g +
                            0.114f * original.b;
                float factor = Mathf.Clamp(0.45f + lum, 0.45f, 1.25f);
                Color tinted = new Color(
                    Mathf.Clamp01(team.r * factor),
                    Mathf.Clamp01(team.g * factor),
                    Mathf.Clamp01(team.b * factor), 1f);
                _block.Clear();
                _block.SetColor("_BaseColor", tinted);
                _block.SetColor("_Color", tinted);
                r.SetPropertyBlock(_block);
                wanted.Add(r);
                count++;
            }
            return count;
        }

        static float BoundsVolume(Renderer r)
        {
            Vector3 s = r.bounds.size;
            return Mathf.Max(0.001f, s.x) *
                   Mathf.Max(0.001f, s.y) *
                   Mathf.Max(0.001f, s.z);
        }

        static Color OriginalColor(Renderer r)
        {
            var mat = r.sharedMaterial;
            if (mat == null) return Color.white;
            if (mat.HasProperty("_BaseColor"))
                return mat.GetColor("_BaseColor");
            return mat.color;
        }

        static readonly string[] SkipKeywords =
        {
            "wheel", "tire", "tyre", "roda", "ban", "light",
            "lampu", "beacon", "cargo", "goods", "cash", "uang",
            "peti", "wake", "buih", "prop", "rotor", "radar",
            "glass", "window", "kaca", "label", "brake", "rem",
            "smoke", "asap", "fire", "api", "shadow", "bayangan",
        };

        static bool IsPaintable(Renderer r)
        {
            if (r == null || !r.enabled) return false;
            if (r is LineRenderer || r is TrailRenderer ||
                r is ParticleSystemRenderer) return false;
            if (r.GetComponent<TextMesh>() != null) return false;
            var mat = r.sharedMaterial;
            if (mat == null || mat.renderQueue >= 3000)
                return false; // transparan: kaca, wake, efek
            string name = r.gameObject.name.ToLowerInvariant();
            foreach (string keyword in SkipKeywords)
                if (name.Contains(keyword)) return false;
            return true;
        }

        // ------------------------------------------ banner markas
        /// <summary>Markas: bangunan terpasang level tertinggi.</summary>
        public BuildingBase Headquarters
        {
            get
            {
                var achievements = AchievementManager.Instance;
                if (achievements != null)
                {
                    var hq = achievements.Headquarters;
                    if (hq != null) return hq;
                }
                var eco = EconomyAndHeatManager.Instance;
                if (eco == null) return null;
                BuildingBase best = null;
                foreach (var b in eco.Buildings)
                {
                    if (b == null || !b.IsPlaced || !b.enabled)
                        continue;
                    if (best == null || b.Level > best.Level ||
                        (b.Level == best.Level &&
                         b.buildingName == "Laundromat" &&
                         best.buildingName != "Laundromat"))
                        best = b;
                }
                return best;
            }
        }

        void RefreshBanner()
        {
            var hq = Headquarters;
            if (hq == null)
            {
                if (_bannerRoot != null)
                    _bannerRoot.SetActive(false);
                _bannerHeadquarters = null;
                _bannerSignature = "";
                return;
            }
            string signature = hq.GetInstanceID() + "|" +
                hq.transform.position.ToString("F1") + "|" +
                CartelName + "|" + EmblemIndex + "|" +
                PrimaryIndex + "|" + SecondaryIndex;
            if (_bannerRoot != null &&
                _bannerHeadquarters == hq &&
                signature == _bannerSignature)
            {
                _bannerRoot.SetActive(true);
                return;
            }
            _bannerSignature = signature;
            _bannerHeadquarters = hq;
            BuildBanner(hq);
        }

        void BuildBanner(BuildingBase hq)
        {
            if (_bannerRoot != null)
            {
                if (Application.isPlaying) Destroy(_bannerRoot);
                else DestroyImmediate(_bannerRoot);
                _bannerRoot = null;
            }
            EnsureBannerMaterials();

            // Ukuran markas dari bounds renderer-nya (tanpa
            // banner lama & label), relatif ke posisi bangunan.
            var bounds = new Bounds(hq.transform.position,
                                    Vector3.zero);
            bool any = false;
            foreach (var r in hq.GetComponentsInChildren
                         <Renderer>(true))
            {
                if (r.GetComponent<TextMesh>() != null) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (!any) return;
            Vector3 center = bounds.center - hq.transform.position;
            float width = Mathf.Clamp(bounds.size.x, 5f, 16f);
            float top = bounds.max.y - hq.transform.position.y;
            float frontZ = bounds.min.z - hq.transform.position.z; // sisi kamera -Z

            // Root di ruang dunia (bukan anak bangunan yang
            // bisa terotasi) agar papan/emblem/nama selalu
            // menghadap kamera isometrik bawaan (-Z).
            _bannerRoot = new GameObject("BannerMarkasTahap42");
            _bannerRoot.transform.position = hq.transform.position;

            // Papan nama horizontal di muka markas (sisi -Z,
            // menghadap kamera isometrik bawaan).
            float boardW = width * 0.92f;
            float boardY = Mathf.Clamp(top * 0.66f, 3.0f,
                                       Mathf.Max(3.0f, top - 1.2f));
            Prim(PrimitiveType.Cube,
                 new Vector3(center.x, boardY, frontZ - 0.22f),
                 new Vector3(boardW, 1.7f, 0.18f), _primaryMat);
            Prim(PrimitiveType.Cube,
                 new Vector3(center.x, boardY - 0.95f,
                             frontZ - 0.22f),
                 new Vector3(boardW, 0.22f, 0.20f), _secondaryMat);
            EmblemQuad(new Vector3(
                           center.x - boardW * 0.5f + 0.95f,
                           boardY, frontZ - 0.34f), 1.45f);
            var nameGo = new GameObject("NamaKartelMarkas");
            nameGo.transform.SetParent(_bannerRoot.transform, false);
            nameGo.transform.localPosition = new Vector3(
                center.x - boardW * 0.5f + 1.85f, boardY,
                frontZ - 0.36f);
            nameGo.transform.localRotation = Quaternion.identity; // TextMesh terbaca dari kamera -Z
            var nameMesh = nameGo.AddComponent<TextMesh>();
            nameMesh.text = CartelName.ToUpperInvariant();
            nameMesh.font = Resources.GetBuiltinResource<Font>(
                "LegacyRuntime.ttf");
            nameMesh.fontSize = 72;
            nameMesh.fontStyle = FontStyle.Bold;
            nameMesh.characterSize = 0.10f;
            nameMesh.anchor = TextAnchor.MiddleLeft;
            nameMesh.alignment = TextAlignment.Left;
            nameMesh.color = SecondaryColor;
            var nameRenderer = nameGo.GetComponent<MeshRenderer>();
            if (nameRenderer != null)
                nameRenderer.sharedMaterial = nameMesh.font.material;

            // Dua banner vertikal menggantung di sisi papan.
            foreach (float side in new[] { -1f, 1f })
            {
                float x = center.x + side * (boardW * 0.5f - 0.75f);
                float bannerTop = boardY - 1.05f;
                Prim(PrimitiveType.Cube,
                     new Vector3(x, bannerTop - 1.7f,
                                 frontZ - 0.20f),
                     new Vector3(1.5f, 3.4f, 0.12f), _primaryMat);
                Prim(PrimitiveType.Cube,
                     new Vector3(x, bannerTop - 3.45f,
                                 frontZ - 0.20f),
                     new Vector3(1.5f, 0.28f, 0.14f),
                     _secondaryMat);
                EmblemQuad(new Vector3(x, bannerTop - 1.55f,
                                       frontZ - 0.30f), 1.15f);
            }
        }

        GameObject Prim(PrimitiveType type, Vector3 localPos,
                        Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(_bannerRoot.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            return go;
        }

        void EmblemQuad(Vector3 localPos, float size)
        {
            // SpriteRenderer emblem prosedural (alpha bentuk
            // emblem), diwarnai warna sekunder.
            var go = new GameObject("EmblemMarkas");
            go.transform.SetParent(_bannerRoot.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation =
                Quaternion.Euler(0f, 180f, 0f);
            go.transform.localScale = new Vector3(size, size, 1f);
            var sprite = go.AddComponent<SpriteRenderer>();
            sprite.sprite = EmblemSprite(EmblemIndex);
            sprite.color = SecondaryColor;
        }

        void EnsureBannerMaterials()
        {
            _primaryMat = MakeLitMaterial(PrimaryColor);
            _secondaryMat = MakeLitMaterial(SecondaryColor);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Transparent Cutout");
            _emblemMat = new Material(shader);
            var tex = EmblemTexture(EmblemIndex);
            if (_emblemMat.HasProperty("_BaseMap"))
                _emblemMat.SetTexture("_BaseMap", tex);
            if (_emblemMat.HasProperty("_MainTex"))
                _emblemMat.SetTexture("_MainTex", tex);
            if (_emblemMat.HasProperty("_BaseColor"))
                _emblemMat.SetColor("_BaseColor", SecondaryColor);
            _emblemMat.color = SecondaryColor;
            if (_emblemMat.HasProperty("_AlphaClip"))
                _emblemMat.SetFloat("_AlphaClip", 1f);
            if (_emblemMat.HasProperty("_Cutoff"))
                _emblemMat.SetFloat("_Cutoff", 0.5f);
            _emblemMat.EnableKeyword("_ALPHATEST_ON");
        }

        static Material MakeLitMaterial(Color color)
        {
            var shader = Shader.Find(
                "Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", 0.25f);
            return mat;
        }

        // --------------------------------------------- emblem 12
        /// <summary>Sprite emblem untuk UI (dibuat prosedural).</summary>
        public static Sprite EmblemSprite(int index)
        {
            index = Mathf.Clamp(index, 0, EmblemCount - 1);
            if (EmblemSprites[index] == null)
            {
                var tex = EmblemTexture(index);
                EmblemSprites[index] = Sprite.Create(tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f);
            }
            return EmblemSprites[index];
        }

        /// <summary>Tekstur emblem putih di atas transparan.</summary>
        public static Texture2D EmblemTexture(int index)
        {
            index = Mathf.Clamp(index, 0, EmblemCount - 1);
            if (EmblemTextures[index] != null)
                return EmblemTextures[index];
            const int size = 96;
            var tex = new Texture2D(size, size,
                                    TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cover = 0f;
                for (int sy = 0; sy < 3; sy++)
                for (int sx = 0; sx < 3; sx++)
                {
                    float px = ((x + (sx + 0.5f) / 3f) / size) *
                               2f - 1f;
                    float py = ((y + (sy + 0.5f) / 3f) / size) *
                               2f - 1f;
                    if (InsideEmblem(index, px, py)) cover++;
                }
                pixels[y * size + x] =
                    new Color(1f, 1f, 1f, cover / 9f);
            }
            tex.SetPixels(pixels);
            tex.Apply();
            EmblemTextures[index] = tex;
            return tex;
        }

        static bool InsideEmblem(int index, float x, float y)
        {
            switch (index)
            {
                case 0: // Tengkorak
                {
                    bool skull = Ellipse(x, y - 0.14f, 0.56f, 0.60f) ||
                        (Mathf.Abs(x) < 0.33f && y > -0.78f &&
                         y < -0.28f);
                    bool eyes = Circle(x + 0.24f, y - 0.12f, 0.15f) ||
                                Circle(x - 0.24f, y - 0.12f, 0.15f);
                    bool nose = Mathf.Abs(x) < 0.09f &&
                                y > -0.30f && y < -0.10f;
                    bool teeth = y < -0.52f &&
                        Mathf.Abs(Mathf.Repeat(x * 6f, 1f) - 0.5f) < 0.14f;
                    return skull && !eyes && !nose && !teeth;
                }
                case 1: // Mahkota
                    return InPolygon(x, y, new[]
                    {
                        -0.78f, -0.55f, -0.78f, 0.45f, -0.38f, -0.02f,
                        0f, 0.68f, 0.38f, -0.02f, 0.78f, 0.45f,
                        0.78f, -0.55f,
                    }) || (Mathf.Abs(x) < 0.78f && y > -0.82f &&
                           y < -0.62f);
                case 2: // Bintang lima
                    return InPolygon(x, y, new[]
                    {
                        0f, 0.88f, 0.21f, 0.29f, 0.84f, 0.27f,
                        0.34f, -0.11f, 0.52f, -0.71f, 0f, -0.36f,
                        -0.52f, -0.71f, -0.34f, -0.11f,
                        -0.84f, 0.27f, -0.21f, 0.29f,
                    });
                case 3: // Ular
                {
                    float curve = 0.42f * Mathf.Sin(y * 3.4f);
                    bool body = Mathf.Abs(x - curve) < 0.17f &&
                                y > -0.80f && y < 0.55f;
                    bool head = Ellipse(x - 0.42f * Mathf.Sin(0.62f * 3.4f),
                                        y - 0.62f, 0.30f, 0.20f);
                    bool eye = Circle(x - 0.42f * Mathf.Sin(0.62f * 3.4f)
                                      - 0.08f, y - 0.68f, 0.055f);
                    return (body || head) && !eye;
                }
                case 4: // Api
                {
                    float t = (y + 0.85f) / 1.75f; // 0 bawah, 1 atas
                    if (t < 0f || t > 1f) return false;
                    float bend = 0.34f * t * t;
                    float half = 0.58f * Mathf.Sin(
                        Mathf.PI * Mathf.Pow(t, 0.62f)) *
                        (1f - 0.52f * t);
                    return Mathf.Abs(x - bend) < half;
                }
                case 5: // Matahari
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    if (r < 0.40f) return true;
                    float a = Mathf.Atan2(y, x);
                    float ray = Mathf.Abs(Mathf.Sin(a * 6f));
                    return r < 0.88f && ray > 0.82f;
                }
                case 6: // Bulan sabit
                    return Circle(x, y, 0.78f) &&
                           !Circle(x - 0.38f, y - 0.14f, 0.66f);
                case 7: // Perisai
                {
                    if (y > 0.72f || y < -0.88f) return false;
                    float half = y > -0.1f ? 0.62f
                        : 0.62f * (1f - Mathf.Pow(
                              (-y - 0.1f) / 0.78f, 1.6f));
                    bool shield = Mathf.Abs(x) < half;
                    bool cross = Mathf.Abs(x) < 0.14f ||
                                 Mathf.Abs(y - 0.18f) < 0.14f;
                    bool border = Mathf.Abs(x) > half - 0.10f ||
                                  y > 0.62f;
                    return shield && (cross || border);
                }
                case 8: // Petir
                    return InPolygon(x, y, new[]
                    {
                        0.22f, 0.90f, -0.48f, -0.08f, -0.02f, -0.08f,
                        -0.30f, -0.90f, 0.52f, 0.16f, 0.04f, 0.16f,
                    });
                case 9: // Mawar
                {
                    float r = Mathf.Sqrt(x * x + (y - 0.12f) *
                                                 (y - 0.12f));
                    float a = Mathf.Atan2(y - 0.12f, x);
                    bool bloom = r < 0.52f + 0.13f *
                                 Mathf.Sin(a * 5f);
                    bool swirl = r > 0.16f && r < 0.30f &&
                        Mathf.Sin(a * 3f + r * 9f) > 0.25f;
                    bool stem = Mathf.Abs(x + 0.08f *
                                Mathf.Sin(y * 4f)) < 0.07f &&
                                y < -0.25f && y > -0.88f;
                    bool leaf = Ellipse(x - 0.34f, y + 0.58f,
                                        0.30f, 0.13f);
                    return (bloom && !swirl) || stem || leaf;
                }
                case 10: // Sayap
                {
                    float ax = Mathf.Abs(x);
                    bool wing = ax > 0.10f && ax < 0.92f &&
                        y > -0.55f + 0.75f * (ax - 0.10f) &&
                        y < 0.55f - 0.25f * (ax - 0.10f);
                    bool feather = Mathf.Abs(Mathf.Repeat(
                        (ax - y * 0.55f) * 4.2f, 1f) - 0.5f) < 0.16f;
                    bool body = Ellipse(x, y - 0.05f, 0.16f, 0.55f);
                    return (wing && !feather) || body;
                }
                default: // Berlian
                {
                    bool gem = InPolygon(x, y, new[]
                    {
                        -0.62f, 0.42f, 0.62f, 0.42f, 0.86f, 0.05f,
                        0f, -0.88f, -0.86f, 0.05f,
                    });
                    bool facet = Mathf.Abs(y - 0.05f) < 0.055f ||
                        Mathf.Abs(x) < 0.05f && y < 0.05f ||
                        Mathf.Abs(Mathf.Abs(x) - 0.62f) < 0.05f &&
                        y > 0.05f;
                    return gem && !facet;
                }
            }
        }

        static bool Circle(float x, float y, float r) =>
            x * x + y * y < r * r;

        static bool Ellipse(float x, float y, float rx, float ry) =>
            (x * x) / (rx * rx) + (y * y) / (ry * ry) < 1f;

        static bool InPolygon(float x, float y, float[] points)
        {
            bool inside = false;
            int n = points.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = points[i * 2], yi = points[i * 2 + 1];
                float xj = points[j * 2], yj = points[j * 2 + 1];
                if ((yi > y) != (yj > y) &&
                    x < (xj - xi) * (y - yi) / (yj - yi) + xi)
                    inside = !inside;
            }
            return inside;
        }
    }
}
