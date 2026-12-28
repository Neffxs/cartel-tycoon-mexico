using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>Mode tampilan peta taktis Tahap 50.</summary>
    public enum TacticalMapMode
    {
        Normal = 0,       // peta biasa, overlay sembunyi
        PoliceHeat = 1,   // heatmap heat polisi per wilayah
        LogisticsFlow = 2,// arus logistik (kendaraan + stok)
        TownProsperity = 3, // kemakmuran kota netral
    }

    /// <summary>
    /// TAHAP 50: Tampilan Heatmap Taktis. Render peta yang
    /// ada tidak diubah; sistem ini menambahkan lapisan tint
    /// transparan di atas tiap zona wilayah TerritoryManager
    /// (10 region peta 1200x1200; koordinat dari TerritoryManager) + label nilai di pusat zona,
    /// diwarnai dinamis dari data nyata:
    /// - Police Heat: Heat global + heat bangunan terpasang
    ///   di wilayah itu + pos pemeriksaan aktif di sana
    ///   (hijau aman -> kuning -> merah panas).
    /// - Logistics Traffic Flow: kurir/van uang yang sedang
    ///   berada di wilayah + stok barang bangunan di sana
    ///   (biru sepi -> tosca -> oranye ramai), berdenyut.
    /// - Town Prosperity: kemakmuran kota netral Tahap 29
    ///   (wilayah tanpa kota: dari bisnis legal terpasang),
    ///   cokelat sepi -> emas -> hijau makmur.
    /// - Normal View: overlay disembunyikan total.
    /// Wilayah terkunci ditint lebih redup. Mode terakhir +
    /// statistik ganti mode disimpan SaveLoadManager.
    /// </summary>
    public class TacticalMapOverlaySystem : MonoBehaviour
    {
        public static TacticalMapOverlaySystem Instance
        { get; private set; }

        public TacticalMapMode Mode { get; private set; } =
            TacticalMapMode.Normal;
        public int ModeSwitches { get; private set; }
        public int OverlayQuadCount => _quads.Count;
        public bool OverlayVisible =>
            _root != null && _root.activeSelf;
        public string LastMessage { get; private set; } =
            "Peta normal.";

        public event Action OnModeChanged;

        class ZoneVisual
        {
            public int regionIndex;
            public GameObject quad;
            public Material material;
            public TextMesh label;
            public float score;
            public string detail = "";
        }

        readonly List<ZoneVisual> _zones = new List<ZoneVisual>();
        readonly List<GameObject> _quads = new List<GameObject>();
        GameObject _root;
        bool _initialized;
        float _time;
        float _refreshTimer;

        void Awake() => Init();
        void Start() => Init();

        /// <summary>
        /// Bangun overlay (idempoten; perekam manual). Objek
        /// overlay DontSave: dibuat ulang tiap sesi, tidak
        /// memanggang quad/material ke scene tersimpan.
        /// </summary>
        public void Init()
        {
            Instance = this;
            if (_initialized) { Refresh(); return; }
            _initialized = true;
            BuildZones();
            Refresh();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void BuildZones()
        {
            var territory = TerritoryManager.Instance ??
                FindFirstObjectByType<TerritoryManager>();
            if (territory != null) territory.Init();
            if (territory == null || territory.regions == null)
                return;
            if (_root != null) DestroyImmediate(_root);
            _zones.Clear();
            _quads.Clear();
            _root = new GameObject("OverlayPetaTaktis");
            _root.hideFlags = HideFlags.DontSaveInEditor |
                              HideFlags.DontSaveInBuild;
            for (int i = 0; i < territory.regions.Length; i++)
            {
                var r = territory.regions[i];
                if (r == null) continue;
                var quad = GameObject.CreatePrimitive(
                    PrimitiveType.Plane);
                quad.name = "TintTaktis_" + r.regionName;
                quad.transform.SetParent(_root.transform, false);
                // Plane 10x10 bawaan -> skala zona wilayah
                // (pola tint wilayah terkunci Tahap 10).
                quad.transform.position = new Vector3(
                    r.center.x, 0.55f, r.center.y);
                quad.transform.localScale = new Vector3(
                    r.half.x * 2f / 10f, 1f, r.half.y * 2f / 10f);
                var col = quad.GetComponent<Collider>();
                if (col != null) DestroyImmediate(col);
                var mat = TransparentMaterial();
                quad.GetComponent<Renderer>().sharedMaterial = mat;
                quad.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                quad.GetComponent<Renderer>().receiveShadows =
                    false;

                var labelGo = new GameObject(
                    "LabelTaktis_" + r.regionName);
                labelGo.transform.SetParent(_root.transform,
                                            false);
                labelGo.transform.position = new Vector3(
                    r.center.x, 7f, r.center.y);
                labelGo.transform.rotation =
                    Quaternion.Euler(55f, 0f, 0f);
                var label = labelGo.AddComponent<TextMesh>();
                label.fontSize = 64;
                label.characterSize = 0.55f;
                label.anchor = TextAnchor.MiddleCenter;
                label.alignment = TextAlignment.Center;
                label.fontStyle = FontStyle.Bold;
                label.color = Color.white;

                _zones.Add(new ZoneVisual
                {
                    regionIndex = i, quad = quad,
                    material = mat, label = label,
                });
                _quads.Add(quad);
                Debug.Log("TAHAP50_QUAD " + r.regionName +
                          " pusat=" + r.center +
                          " setengah=" + r.half +
                          " pos=" + quad.transform.position +
                          " skala=" + quad.transform.localScale +
                          " batas=" + quad.GetComponent<Renderer>()
                              .bounds);
            }
        }

        static Material TransparentMaterial()
        {
            // URP Lit + keyword transparan: pola tint
            // wilayah terkunci Tahap 10 yang terbukti tampil.
            var shader = Shader.Find(
                "Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine
                .Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine
                .Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f); // dua sisi: tint tanah
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering
                .RenderQueue.Transparent + 100;
            return m;
        }

        /// <summary>Ganti mode tampilan (tombol UI taktis).</summary>
        public void SetMode(TacticalMapMode mode)
        {
            Init();
            if (Mode != mode) ModeSwitches++;
            Mode = mode;
            LastMessage = ModeName(mode, english: false);
            Refresh();
            OnModeChanged?.Invoke();
            Debug.Log("TAHAP50_MODE mode=" + Mode +
                      " quad=" + OverlayQuadCount +
                      " terlihat=" + OverlayVisible);
        }

        public static string ModeName(TacticalMapMode mode,
                                      bool english) => mode switch
        {
            TacticalMapMode.PoliceHeat => english
                ? "POLICE HEAT HEATMAP" : "HEATMAP HEAT POLISI",
            TacticalMapMode.LogisticsFlow => english
                ? "LOGISTICS TRAFFIC FLOW" : "ARUS LOGISTIK",
            TacticalMapMode.TownProsperity => english
                ? "TOWN PROSPERITY" : "KEMAKMURAN KOTA",
            _ => english ? "NORMAL VIEW" : "TAMPILAN NORMAL",
        };

        void Update()
        {
            if (Application.isPlaying && _initialized)
                Tick(Time.deltaTime);
        }

        /// <summary>Denyut + segarkan skor berkala (perekam manual).</summary>
        public void Tick(float dt)
        {
            _time += dt;
            _refreshTimer -= dt;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 0.5f;
                Refresh();
            }
            else if (Mode != TacticalMapMode.Normal)
                ApplyColors(pulse: true);
        }

        /// <summary>Hitung ulang skor semua wilayah dari data nyata.</summary>
        public void Refresh()
        {
            if (_zones.Count == 0) BuildZones();
            if (_root != null)
                _root.SetActive(Mode != TacticalMapMode.Normal);
            if (Mode == TacticalMapMode.Normal) return;
            foreach (var z in _zones)
            {
                z.score = ComputeScore(z.regionIndex,
                                       out z.detail);
                var territory = TerritoryManager.Instance;
                string region = territory != null &&
                    territory.regions != null &&
                    z.regionIndex < territory.regions.Length
                    ? territory.regions[z.regionIndex].regionName
                    : "?";
                z.label.text = region.ToUpperInvariant() +
                               "\n" + z.detail;
            }
            ApplyColors(pulse: false);
        }

        void ApplyColors(bool pulse)
        {
            var territory = TerritoryManager.Instance;
            foreach (var z in _zones)
            {
                bool unlocked = territory != null &&
                    territory.IsRegionUnlocked(z.regionIndex);
                Color c = ScoreColor(Mode, z.score);
                float alpha = unlocked ? 0.42f : 0.16f;
                if (pulse && Mode == TacticalMapMode.LogisticsFlow)
                    alpha += Mathf.Sin(_time * 3.2f +
                                       z.regionIndex) * 0.08f;
                c.a = Mathf.Clamp01(alpha);
                z.material.SetColor("_BaseColor", c);
                z.material.SetColor("_Color", c);
                z.label.color = unlocked
                    ? Color.white
                    : new Color(0.75f, 0.75f, 0.75f, 0.8f);
            }
        }

        static Color ScoreColor(TacticalMapMode mode, float s)
        {
            s = Mathf.Clamp01(s);
            (Color lo, Color mid, Color hi) = mode switch
            {
                TacticalMapMode.PoliceHeat => (
                    new Color(0.15f, 0.75f, 0.25f),
                    new Color(0.98f, 0.80f, 0.15f),
                    new Color(0.92f, 0.16f, 0.10f)),
                TacticalMapMode.LogisticsFlow => (
                    new Color(0.10f, 0.25f, 0.75f),
                    new Color(0.10f, 0.80f, 0.75f),
                    new Color(0.98f, 0.55f, 0.10f)),
                _ => (
                    new Color(0.45f, 0.32f, 0.18f),
                    new Color(0.95f, 0.78f, 0.20f),
                    new Color(0.20f, 0.85f, 0.35f)),
            };
            return s < 0.5f
                ? Color.Lerp(lo, mid, s * 2f)
                : Color.Lerp(mid, hi, (s - 0.5f) * 2f);
        }

        /// <summary>Skor 0..1 wilayah pada mode aktif + labelnya.</summary>
        public float ScoreOf(int regionIndex)
        {
            foreach (var z in _zones)
                if (z.regionIndex == regionIndex) return z.score;
            return 0f;
        }

        public string DetailOf(int regionIndex)
        {
            foreach (var z in _zones)
                if (z.regionIndex == regionIndex) return z.detail;
            return "";
        }

        float ComputeScore(int regionIndex, out string detail)
        {
            var territory = TerritoryManager.Instance;
            var eco = EconomyAndHeatManager.Instance;
            switch (Mode)
            {
                case TacticalMapMode.PoliceHeat:
                {
                    float global = eco != null
                        ? eco.GlobalHeat / 100f : 0f;
                    float localHeat = 0f;
                    int hot = 0;
                    if (eco != null)
                        foreach (var b in eco.Buildings)
                        {
                            if (b == null || !b.IsPlaced ||
                                b.heatGeneratedPerTick <= 0f)
                                continue;
                            if (territory != null &&
                                territory.RegionIndexAt(
                                    b.transform.position) ==
                                regionIndex)
                            {
                                localHeat +=
                                    b.heatGeneratedPerTick;
                                hot++;
                            }
                        }
                    int checkpoints = 0;
                    var cp = PoliceCheckpointSystem.Instance;
                    if (cp != null && territory != null)
                        foreach (var p in cp.CheckpointPositions)
                            if (territory.RegionIndexAt(p) ==
                                regionIndex)
                                checkpoints++;
                    float score = Mathf.Clamp01(
                        global * 0.55f +
                        Mathf.Min(0.35f, localHeat * 2.2f) +
                        Mathf.Min(0.24f, checkpoints * 0.12f));
                    detail = "HEAT " +
                             Mathf.RoundToInt(score * 100f) +
                             "%  gedung panas " + hot +
                             "  pos " + checkpoints;
                    return score;
                }
                case TacticalMapMode.LogisticsFlow:
                {
                    int vehicles = 0;
                    var fleet =
                        FindFirstObjectByType<CourierFleet>();
                    if (fleet != null && territory != null)
                    {
                        foreach (var c in fleet.Couriers)
                            if (c != null && territory
                                    .RegionIndexAt(
                                        c.transform.position) ==
                                regionIndex)
                                vehicles++;
                        foreach (var v in fleet.Vans)
                            if (v != null && territory
                                    .RegionIndexAt(
                                        v.transform.position) ==
                                regionIndex)
                                vehicles++;
                    }
                    int stock = 0;
                    if (eco != null && territory != null)
                        foreach (var b in eco.Buildings)
                        {
                            if (b == null || !b.IsPlaced ||
                                territory.RegionIndexAt(
                                    b.transform.position) !=
                                regionIndex)
                                continue;
                            if (b is ProductionBuilding prod)
                                stock += prod.StoredGoods +
                                         prod.StoredInput;
                            else if (b is WarehouseBuilding wh)
                                stock += wh.StoredGoods;
                        }
                    float score = Mathf.Clamp01(
                        Mathf.Min(0.65f, vehicles / 3f * 0.65f) +
                        Mathf.Min(0.35f, stock / 60f * 0.35f));
                    detail = "KENDARAAN " + vehicles +
                             "  STOK " + stock;
                    return score;
                }
                case TacticalMapMode.TownProsperity:
                {
                    var towns = TownProsperityManager.Instance;
                    if (towns != null)
                        foreach (var t in towns.Towns)
                            if (t.regionIndex == regionIndex)
                            {
                                detail = "MAKMUR " +
                                    Mathf.RoundToInt(
                                        t.prosperity) +
                                    "%  OPINI " +
                                    Mathf.RoundToInt(t.opinion) +
                                    "%";
                                return Mathf.Clamp01(
                                    t.prosperity / 100f);
                            }
                    int fronts = 0;
                    if (eco != null && territory != null)
                        foreach (var b in eco.Buildings)
                            if (b is FrontBusinessBuilding &&
                                b.IsPlaced &&
                                territory.RegionIndexAt(
                                    b.transform.position) ==
                                regionIndex)
                                fronts++;
                    float score = Mathf.Clamp01(
                        0.22f + fronts * 0.18f);
                    detail = "BISNIS LEGAL " + fronts +
                             "  MAKMUR " +
                             Mathf.RoundToInt(score * 100f) + "%";
                    return score;
                }
                default:
                    detail = "";
                    return 0f;
            }
        }

        /// <summary>Reset statistik (game baru).</summary>
        public void ResetTactical()
        {
            Mode = TacticalMapMode.Normal;
            ModeSwitches = 0;
            Refresh();
        }

        /// <summary>Pulihkan mode + statistik dari save JSON.</summary>
        public void RestoreState(int mode, int modeSwitches)
        {
            Init();
            Mode = (TacticalMapMode)Mathf.Clamp(mode, 0, 3);
            ModeSwitches = Mathf.Max(0, modeSwitches);
            Refresh();
        }
    }
}
