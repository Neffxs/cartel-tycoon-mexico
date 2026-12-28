using System;
using UnityEngine;
using UnityEngine.EventSystems;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 10: ekspansi wilayah. Peta 1200x1200 punya 10 region;
    /// Valle Inicial terbuka dari awal, 9 region lain terkunci di balik
    /// border tint + marker harga unlock. Placement bangunan/jalan
    /// dilarang di region terkunci (dicek BuildingPlacementSystem dan
    /// RoadPlacementSystem lewat <see cref="IsUnlockedAt"/>). Unlock
    /// dengan tap/klik marker (atau <see cref="TryUnlock"/> dari UI):
    /// CleanCash dipotong, border+marker hilang, launderette kota netral
    /// dan airstrip penyelundupan di region itu terungkap.
    /// </summary>
    public class TerritoryManager : MonoBehaviour
    {
        [Serializable]
        public class RegionInfo
        {
            public string regionName;
            [Tooltip("(pusatX, pusatZ) zona bangun region.")]
            public Vector2 center;
            [Tooltip("(setengahX, setengahZ) zona bangun region.")]
            public Vector2 half;
            public int unlockPrice;
            public bool unlocked;
            [Tooltip("Overlay tint + rangka border; hilang saat unlock.")]
            public GameObject borderRoot;
            [Tooltip("Marker melayang harga unlock; hilang saat unlock.")]
            public GameObject markerRoot;
            [Tooltip("Launderette + airstrip tersembunyi; tampil saat unlock.")]
            public GameObject revealRoot;
        }

        public static TerritoryManager Instance { get; private set; }

        public RegionInfo[] regions;
        public UnityEngine.Camera viewCamera;

        public event Action<RegionInfo> OnRegionUnlocked;

        float _time;
        bool _initialized;

        void Awake() => Init();

        /// <summary>Inisialisasi (juga dipanggil perekam preview edit mode).</summary>
        public void Init()
        {
            if (_initialized) { Instance = this; return; }
            _initialized = true;
            Instance = this;
            if (viewCamera == null) viewCamera = UnityEngine.Camera.main;
            ApplyStates();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Samakan visibilitas border/marker/reveal dengan status.</summary>
        public void ApplyStates()
        {
            if (regions == null) return;
            foreach (RegionInfo r in regions)
            {
                if (r.borderRoot != null) r.borderRoot.SetActive(!r.unlocked);
                if (r.markerRoot != null) r.markerRoot.SetActive(!r.unlocked);
                if (r.revealRoot != null) r.revealRoot.SetActive(r.unlocked);
            }
        }

        /// <summary>
        /// Tahap 14: pulihkan status unlock dari save JSON (tanpa biaya).
        /// Reveal region terbuka ditampilkan + launderette terdaftar;
        /// region terkunci disembunyikan + launderette dilepas.
        /// </summary>
        public void RestoreUnlocked(bool[] unlockedStates)
        {
            Init();
            if (regions == null || unlockedStates == null) return;
            for (int i = 0; i < regions.Length; i++)
            {
                RegionInfo r = regions[i];
                r.unlocked = i < unlockedStates.Length && unlockedStates[i];
                // Valle Inicial selalu terbuka (bukan indeks 0:
                // urutan region peta dimulai Frontera Oeste).
                if (r.regionName == "Valle Inicial") r.unlocked = true;
                if (r.revealRoot != null)
                    foreach (BuildingBase b in
                             r.revealRoot.GetComponentsInChildren<BuildingBase>(true))
                    {
                        if (r.unlocked)
                        {
                            b.enabled = true;
                            b.RegisterBuilding();
                        }
                        else if (EconomyAndHeatManager.Instance != null)
                            EconomyAndHeatManager.Instance.UnregisterBuilding(b);
                    }
            }
            ApplyStates();
        }

        /// <summary>Indeks region yang memuat titik, -1 bila di luar semua.</summary>
        public int RegionIndexAt(Vector3 p)
        {
            if (regions == null) return -1;
            for (int i = 0; i < regions.Length; i++)
            {
                RegionInfo r = regions[i];
                if (Mathf.Abs(p.x - r.center.x) <= r.half.x + 0.01f &&
                    Mathf.Abs(p.z - r.center.y) <= r.half.y + 0.01f)
                    return i;
            }
            return -1;
        }

        /// <summary>True bila titik berada di region yang sudah terbuka.</summary>
        public bool IsUnlockedAt(Vector3 p)
        {
            int i = RegionIndexAt(p);
            return i >= 0 && regions[i].unlocked;
        }

        /// <summary>
        /// True bila titik berada di dalam region yang masih
        /// terkunci. Titik di celah antar-region (highway) bukan
        /// region terkunci: rute kurir boleh melintasinya, tetapi
        /// tidak boleh masuk wilayah terkunci.
        /// </summary>
        public bool IsLockedAt(Vector3 p)
        {
            int i = RegionIndexAt(p);
            return i >= 0 && !regions[i].unlocked;
        }

        public bool IsRegionUnlocked(int index) =>
            regions != null && index >= 0 && index < regions.Length &&
            regions[index].unlocked;

        /// <summary>
        /// Buka region: potong CleanCash, hilangkan border+marker,
        /// ungkap launderette + airstrip, daftarkan launderette ke ekonomi.
        /// </summary>
        public bool TryUnlock(int index)
        {
            Init();
            if (regions == null || index < 0 || index >= regions.Length)
                return false;
            RegionInfo r = regions[index];
            if (r.unlocked) return false;

            var economy = EconomyAndHeatManager.Instance;
            if (economy != null && r.unlockPrice > 0 &&
                !economy.TrySpendCleanCash(r.unlockPrice))
            {
                Debug.Log("TAHAP10_UNLOCK_GAGAL region=" + r.regionName +
                          " harga=" + r.unlockPrice + " CleanCash kurang");
                return false;
            }

            r.unlocked = true;
            if (r.borderRoot != null) r.borderRoot.SetActive(false);
            if (r.markerRoot != null) r.markerRoot.SetActive(false);
            if (r.revealRoot != null)
            {
                r.revealRoot.SetActive(true);
                // Launderette kota netral mulai beroperasi & terdaftar.
                foreach (BuildingBase b in
                         r.revealRoot.GetComponentsInChildren<BuildingBase>(true))
                {
                    b.enabled = true;
                    b.RegisterBuilding();
                }
            }
            Debug.Log("TAHAP10_UNLOCK region=" + r.regionName +
                      " harga=" + r.unlockPrice +
                      " clean=" + (economy != null ? economy.CleanCash : -1));
            OnRegionUnlocked?.Invoke(r);
            return true;
        }

        void Update()
        {
            Tick(Time.deltaTime);
            HandleTapInput();
        }

        /// <summary>Animasi marker melayang (perekam memanggil manual).</summary>
        public void Tick(float dt)
        {
            _time += dt;
            if (regions == null) return;
            for (int i = 0; i < regions.Length; i++)
            {
                RegionInfo r = regions[i];
                if (r.unlocked || r.markerRoot == null ||
                    !r.markerRoot.activeSelf) continue;
                Vector3 pos = r.markerRoot.transform.position;
                pos.y = 16f + Mathf.Sin(_time * 1.6f + i * 0.7f) * 1.2f;
                r.markerRoot.transform.position = pos;
            }
        }

        void HandleTapInput()
        {
            bool down;
            Vector2 pos;
            int fingerId = -1;
            if (Input.touchCount == 1)
            {
                Touch t = Input.GetTouch(0);
                fingerId = t.fingerId;
                pos = t.position;
                down = t.phase == TouchPhase.Began;
            }
            else
            {
                pos = Input.mousePosition;
                down = Input.GetMouseButtonDown(0);
            }
            if (!down || IsOverUI(fingerId)) return;
            TryTapUnlock(pos);
        }

        /// <summary>Tap/klik layar: bila kena marker, coba unlock region-nya.</summary>
        public bool TryTapUnlock(Vector2 screenPos)
        {
            Init();
            if (viewCamera == null) return false;
            Ray ray = viewCamera.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out RaycastHit hit, 2000f)) return false;
            var marker = hit.collider.GetComponentInParent<TerritoryMarker>();
            if (marker == null) return false;
            return TryUnlock(marker.regionIndex);
        }

        static bool IsOverUI(int fingerId)
        {
            if (EventSystem.current == null) return false;
            return fingerId >= 0
                ? EventSystem.current.IsPointerOverGameObject(fingerId)
                : EventSystem.current.IsPointerOverGameObject();
        }
    }
}
