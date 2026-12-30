using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GameTycoon.Camera;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>
    /// Sistem penempatan bangunan:
    /// - Preview muncul di tengah pandangan kamera.
    /// - User menyeret preview (1 jari / klik kiri), posisi menempel (snap)
    ///   ke grid 2x2.
    /// - Tombol melayang Confirm (Pasang) dan Cancel (Batal) mengikuti
    ///   preview di layar.
    /// Preview hijau = posisi sah, merah = di luar tanah / menabrak bangunan.
    /// </summary>
    public class BuildingPlacementSystem : MonoBehaviour
    {
        [Header("Referensi")]
        public GameObject buildingPrefab;
        [Tooltip("Pilihan prefab bangunan (Farm, Lab, Warehouse, Laundromat, ExportDock).")]
        public GameObject[] buildingOptions;
        public MobileIsometricCamera isoCamera;
        public UnityEngine.Camera viewCamera;
        public RectTransform canvasRect;
        public Button buildButton;
        public Button confirmButton;
        public Button cancelButton;

        [Header("Grid & Tanah")]
        public float gridSize = 2f;
        [Tooltip("Setengah ukuran ground 50x50.")]
        public float groundHalfSize = 25f;
        [Tooltip("Ukuran tapak bangunan (lebar x panjang).")]
        public Vector2 footprint = new Vector2(4f, 4f);
        [Tooltip("Zona bangun region peta 1200: (pusatX, pusatZ, setengahX, setengahZ). Kosong = groundHalfSize lama.")]
        public Vector4[] buildableZones;
        [Tooltip("Overlay grid halus: hanya tampil saat menempatkan bangunan.")]
        public GameObject[] gridOverlays;

        GameObject _preview;
        Renderer[] _previewRenderers;
        Material[] _originalMaterials;
        Material _ghostValid;
        Material _ghostInvalid;
        bool _isValid;
        readonly List<GameObject> _gridPads =
            new List<GameObject>();
        bool _dragging;
        // Patch14 toast wilayah terkunci.
        GameObject _toastRoot;
        Text _toastText;
        float _toastUntil;
        int _toastRegion = -1;
        // Selisih preview - titik sentuh saat drag mulai, agar
        // preview tidak melompat ke bawah jari.
        Vector3 _dragOffset;
        struct Placed { public Vector3 pos; public Vector2 fp; }
        readonly List<Placed> _placed = new List<Placed>();
        Vector2 _previewFootprint = new Vector2(4f, 4f);
        public Vector2 PreviewFootprint => _previewFootprint;

        public bool IsPlacing => _preview != null;
        public bool PreviewIsValid => _isValid;
        public Vector3 PreviewPosition => _preview != null ? _preview.transform.position : Vector3.zero;

        void Awake() => Init();

        bool _initialized;

        /// <summary>Inisialisasi (juga dipanggil perekam preview di edit mode).</summary>
        public void Init()
        {
            if (_initialized) return;
            _initialized = true;
            if (viewCamera == null) viewCamera = UnityEngine.Camera.main;
            if (isoCamera == null && viewCamera != null)
                isoCamera = viewCamera.GetComponent<MobileIsometricCamera>();

            _ghostValid = MakeGhostMaterial(new Color(0.2f, 1f, 0.35f, 0.55f));
            _ghostInvalid = MakeGhostMaterial(new Color(1f, 0.2f, 0.2f, 0.55f));

            if (buildButton != null)
            {
                buildButton.onClick.AddListener(StartPlacement);
                // Duplikat drawer BANGUN (kartu tanpa harga):
                // sembunyikan permanen, onClick tetap utuh.
                buildButton.gameObject.SetActive(false);
            }
            CollectGridPads();
            if (confirmButton != null) confirmButton.onClick.AddListener(ConfirmPlacement);
            if (cancelButton != null) cancelButton.onClick.AddListener(CancelPlacement);
            SetFloatingButtonsVisible(false);
            SetGridVisible(false); // grid sembunyi saat main normal
        }

        /// <summary>
        /// Pad zona bangun bertekstur grid oranye (Pad_* /
        /// Peta1200_PadGrid) adalah grid tanah yang selama ini
        /// selalu tampil karena gridOverlays kosong. Kumpulkan
        /// sekali agar hanya tampil saat mode pasang bangunan
        /// atau drag jalan aktif.
        /// </summary>
        void CollectGridPads()
        {
            _gridPads.Clear();
            foreach (var r in FindObjectsByType<Renderer>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (!r.gameObject.name.StartsWith("Pad_")) continue;
                var mat = r.sharedMaterial;
                if (mat == null ||
                    !mat.name.Contains("PadGrid")) continue;
                _gridPads.Add(r.gameObject);
            }
        }

        public int GridPadCount => _gridPads.Count;
        public int GridPadsActive
        {
            get
            {
                int n = 0;
                foreach (var g in _gridPads)
                    if (g != null && g.activeSelf) n++;
                return n;
            }
        }

        public void SetGridVisible(bool visible)
        {
            if (gridOverlays != null)
                foreach (GameObject g in gridOverlays)
                    if (g != null) g.SetActive(visible);
            foreach (GameObject g in _gridPads)
                if (g != null) g.SetActive(visible);
        }
        public bool GridVisible => GridPadsActive > 0;

        void Update()
        {
            if (_toastRoot != null && _toastRoot.activeSelf &&
                Time.unscaledTime > _toastUntil)
                _toastRoot.SetActive(false);
            if (_preview == null) return;
            HandleDragInput();
            RefreshFloatingButtons();
        }

        // ------------------------------------------------------------ mulai/selesai
        /// <summary>Tahap 14: kosongkan registry tapak (sebelum load).</summary>
        public void ClearPlacedRegistry()
        {
            CancelPlacement();
            _placed.Clear();
            MapSpatialRegistry.ClearGameplayBuildings();
        }

        /// <summary>Tahap 14: daftarkan tapak bangunan hasil load save.</summary>
        public void RegisterPlaced(BuildingBase building)
        {
            if (building == null) return;
            _placed.Add(new Placed
            {
                pos = building.transform.position,
                fp = building.footprint,
            });
            string conflict = MapSpatialRegistry.RegisterGameplayBuilding(
                GameplayBuildingId(building.gameObject),
                building.transform.position,
                building.footprint, MapLayoutData.Current.safeMargin);
            if (conflict != null)
                Debug.LogWarning("MAP_OCCUPANCY_EXISTING_BUILDING id=" +
                                 building.GetInstanceID() + " overlaps=" +
                                 conflict);
        }

        /// <summary>Pilih prefab dari buildingOptions lalu mulai placement.</summary>
        public void SelectBuilding(int index)
        {
            if (buildingOptions == null || index < 0 || index >= buildingOptions.Length)
                return;
            StartPlacement(buildingOptions[index]);
        }

        public void StartPlacement() => StartPlacement(buildingPrefab);

        public void StartPlacement(GameObject prefab)
        {
            Init();
            if (_preview != null || prefab == null) return;
            buildingPrefab = prefab;

            var bb = buildingPrefab.GetComponent<BuildingBase>();
            _previewFootprint = bb != null ? bb.footprint : footprint;
            Vector3 center = isoCamera != null ? isoCamera.CenterGroundPoint : Vector3.zero;
            _preview = Instantiate(buildingPrefab, Snap(center), Quaternion.identity);
            _preview.name = "PreviewBangunan";

            _previewRenderers = _preview.GetComponentsInChildren<Renderer>();
            _originalMaterials = new Material[_previewRenderers.Length];
            for (int i = 0; i < _previewRenderers.Length; i++)
                _originalMaterials[i] = _previewRenderers[i].sharedMaterial;

            // Preview tidak boleh menghalangi NavMesh / fisika.
            foreach (var col in _preview.GetComponentsInChildren<Collider>())
                col.isTrigger = true;
            var obstacle = _preview.GetComponent<NavMeshObstacle>();
            if (obstacle != null) obstacle.enabled = false;
            var building = _preview.GetComponent<BuildingBase>();
            if (building != null)
            {
                building.enabled = false;
                // Tahap 50: biaya/laju dari GameBalanceConfig.json.
                GameBalanceConfig.ApplyTo(building);
            }

            UpdateValidityAndGhost();
            SetGridVisible(true);
            SetFloatingButtonsVisible(true);
            RefreshFloatingButtons();
            // Selama placement, 1 jari = seret preview; kamera
            // tidak ikut bergeser sama sekali.
            if (isoCamera != null) isoCamera.SuppressPan = true;
        }

        public void ConfirmPlacement()
        {
            if (_preview == null || !_isValid) return;
            Vector3 position = _preview.transform.position;
            if (!MapSpatialRegistry.CanPlaceBuilding(
                    position, _previewFootprint,
                    MapLayoutData.Current.safeMargin))
            {
                UpdateValidityAndGhost();
                return;
            }

            // Bayar biaya bangun; batal bila CleanCash tidak cukup.
            var previewBuilding = _preview.GetComponent<BuildingBase>();
            int cost = previewBuilding != null ? previewBuilding.buildCost : 0;
            if (cost > 0 && EconomyAndHeatManager.Instance != null &&
                !EconomyAndHeatManager.Instance.TrySpendCleanCash(cost))
            {
                Debug.Log("PLACEMENT_GAGAL biaya=" + cost + " CleanCash kurang");
                return;
            }

            for (int i = 0; i < _previewRenderers.Length; i++)
                _previewRenderers[i].sharedMaterial = _originalMaterials[i];
            foreach (var col in _preview.GetComponentsInChildren<Collider>())
                col.isTrigger = false;
            var obstacle = _preview.GetComponent<NavMeshObstacle>();
            if (obstacle != null) obstacle.enabled = true;
            var building = _preview.GetComponent<BuildingBase>();
            if (building != null)
            {
                building.enabled = true;
                building.RegisterBuilding();
            }

            _preview.name = building != null ? building.buildingName : "Bangunan";
            _placed.Add(new Placed { pos = position, fp = _previewFootprint });
            string conflict = MapSpatialRegistry.RegisterGameplayBuilding(
                GameplayBuildingId(_preview), position, _previewFootprint,
                MapLayoutData.Current.safeMargin);
            if (conflict != null)
                Debug.LogError("MAP_OCCUPANCY_CONFIRM_RACE id=" +
                               _preview.GetInstanceID() + " overlaps=" +
                               conflict);
            _preview = null;
            EndDrag();
            if (isoCamera != null) isoCamera.SuppressPan = false;
            SetGridVisible(false);
            SetFloatingButtonsVisible(false);
        }

        public void CancelPlacement()
        {
            if (_preview == null) return;
            if (Application.isPlaying) Destroy(_preview);
            else DestroyImmediate(_preview);
            _preview = null;
            EndDrag();
            if (isoCamera != null) isoCamera.SuppressPan = false;
            SetGridVisible(false);
            SetFloatingButtonsVisible(false);
        }

        // ------------------------------------------------------------------- seret
        void HandleDragInput()
        {
            bool pointerDown, pointerHeld, pointerUp;
            Vector2 pointerPos;
            int fingerId = -1;

            if (Input.touchCount == 1)
            {
                Touch t = Input.GetTouch(0);
                fingerId = t.fingerId;
                pointerPos = t.position;
                pointerDown = t.phase == TouchPhase.Began;
                pointerHeld = t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary;
                pointerUp = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
            }
            else if (Input.touchCount == 0)
            {
                pointerPos = Input.mousePosition;
                pointerDown = Input.GetMouseButtonDown(0);
                pointerHeld = Input.GetMouseButton(0);
                pointerUp = Input.GetMouseButtonUp(0);
            }
            else
            {
                // 2+ jari = pinch kamera; jangan jatuh ke mouse
                // dan jangan seret preview.
                EndDrag();
                return;
            }

            // Seret dari mana saja di dunia (bukan hanya tepat di
            // preview): offset jaga agar preview tidak melompat.
            // Mulai di atas UI/drawer = bukan drag placement.
            if (pointerDown && !IsOverUI(fingerId) &&
                TryGroundPoint(pointerPos, out Vector3 downGround))
            {
                _dragging = true;
                _dragOffset = _preview.transform.position -
                              downGround;
                _dragOffset.y = 0f;
            }

            // Jari meluncur ke atas UI: preview berhenti, tidak
            // mengejar di bawah drawer.
            if (_dragging && pointerHeld && !IsOverUI(fingerId) &&
                TryGroundPoint(pointerPos, out Vector3 ground))
                MovePreviewTo(ground + _dragOffset);

            if (pointerUp) EndDrag();
        }

        void EndDrag()
        {
            // SuppressPan dilepas Confirm/Cancel, bukan di sini:
            // kamera tetap diam selama placement berlangsung.
            _dragging = false;
        }

        bool PointerNearPreview(Vector2 screenPos)
        {
            if (!TryGroundPoint(screenPos, out Vector3 ground)) return false;
            Vector3 p = _preview.transform.position;
            return Mathf.Abs(ground.x - p.x) <= _previewFootprint.x * 0.75f + 1f
                && Mathf.Abs(ground.z - p.z) <= _previewFootprint.y * 0.75f + 1f;
        }

        bool TryGroundPoint(Vector2 screenPos, out Vector3 point)
        {
            point = Vector3.zero;
            if (viewCamera == null) return false;
            Ray ray = viewCamera.ScreenPointToRay(screenPos);
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (!plane.Raycast(ray, out float dist)) return false;
            point = ray.GetPoint(dist);
            return true;
        }

        /// <summary>Pindahkan preview ke titik tanah, menempel ke grid 2x2.</summary>
        public void MovePreviewTo(Vector3 groundPoint)
        {
            if (_preview == null) return;
            _preview.transform.position = Snap(groundPoint);
            UpdateValidityAndGhost();
            RefreshFloatingButtons();
        }

        Vector3 Snap(Vector3 p)
        {
            float x = Mathf.Round(p.x / gridSize) * gridSize;
            float z = Mathf.Round(p.z / gridSize) * gridSize;
            if (buildableZones != null && buildableZones.Length > 0)
            {
                // Jepit ke zona bangun region terdekat (peta 800x800).
                Vector4 best = buildableZones[0];
                float bestDist = float.MaxValue;
                foreach (Vector4 zn in buildableZones)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - zn.x) - zn.z);
                    float dz = Mathf.Max(0f, Mathf.Abs(z - zn.y) - zn.w);
                    float d = dx * dx + dz * dz;
                    if (d < bestDist) { bestDist = d; best = zn; }
                }
                x = Mathf.Clamp(x, best.x - best.z + _previewFootprint.x * 0.5f,
                                   best.x + best.z - _previewFootprint.x * 0.5f);
                z = Mathf.Clamp(z, best.y - best.w + _previewFootprint.y * 0.5f,
                                   best.y + best.w - _previewFootprint.y * 0.5f);
                // Jaga tetap snap grid 2x2 setelah penjepitan tepi zona.
                x = Mathf.Round(x / gridSize) * gridSize;
                z = Mathf.Round(z / gridSize) * gridSize;
            }
            else
            {
                float limitX = groundHalfSize - _previewFootprint.x * 0.5f;
                float limitZ = groundHalfSize - _previewFootprint.y * 0.5f;
                x = Mathf.Clamp(x, -limitX, limitX);
                z = Mathf.Clamp(z, -limitZ, limitZ);
            }
            return new Vector3(x, OrganicMexicoOverhaul.HeightAt(x, z), z);
        }

        bool InsideBuildableZone(Vector3 p)
        {
            if (buildableZones == null || buildableZones.Length == 0)
                return Mathf.Abs(p.x) + _previewFootprint.x * 0.5f <= groundHalfSize + 0.01f
                    && Mathf.Abs(p.z) + _previewFootprint.y * 0.5f <= groundHalfSize + 0.01f;
            foreach (Vector4 zn in buildableZones)
                if (Mathf.Abs(p.x - zn.x) + _previewFootprint.x * 0.5f <= zn.z + 0.01f &&
                    Mathf.Abs(p.z - zn.y) + _previewFootprint.y * 0.5f <= zn.w + 0.01f)
                    // Tahap 10: dilarang bangun di region terkunci.
                    return TerritoryManager.Instance == null ||
                           TerritoryManager.Instance.IsUnlockedAt(p);
            return false;
        }

        void UpdateValidityAndGhost()
        {
            Vector3 p = _preview.transform.position;
            _isValid = InsideBuildableZone(p);
            // Tahap 36: Hidden Cove Dock hanya sah di garis pantai
            // barat (x <= -350, dermaganya menjorok ke laut).
            // Di darat ghost merah, bangunan lain tidak terpengaruh.
            if (_isValid && _preview != null)
            {
                var previewBuilding =
                    _preview.GetComponent<BuildingBase>();
                if (previewBuilding != null &&
                    previewBuilding.buildingName ==
                        "Hidden Cove Dock" && p.x > -350f)
                    _isValid = false;
            }
            if (_isValid)
            {
                foreach (Placed placed in _placed)
                {
                    if (Mathf.Abs(placed.pos.x - p.x) < (_previewFootprint.x + placed.fp.x) * 0.5f - 0.01f
                        && Mathf.Abs(placed.pos.z - p.z) < (_previewFootprint.y + placed.fp.y) * 0.5f - 0.01f)
                    {
                        _isValid = false;
                        break;
                    }
                }
            }
            if (_isValid)
                _isValid = MapSpatialRegistry.CanPlaceBuilding(
                    p, _previewFootprint,
                    MapLayoutData.Current.safeMargin);

            // Patch14: mencoba menempatkan di region terkunci
            // -> toast menyebut nama regionnya dengan jelas.
            if (!_isValid && TerritoryManager.Instance != null)
            {
                int ri = TerritoryManager.Instance.RegionIndexAt(p);
                if (ri >= 0 && !TerritoryManager.Instance
                        .IsRegionUnlocked(ri) &&
                    (ri != _toastRegion ||
                     Time.unscaledTime > _toastUntil))
                {
                    _toastRegion = ri;
                    ShowLockedToast(TerritoryManager.Instance
                        .regions[ri].regionName);
                }
            }
            Material ghost = _isValid ? _ghostValid : _ghostInvalid;
            foreach (Renderer r in _previewRenderers) r.sharedMaterial = ghost;
            if (confirmButton != null) confirmButton.interactable = _isValid;
        }

        // ---------------------------------------------------------- tombol melayang
        void SetFloatingButtonsVisible(bool visible)
        {
            if (confirmButton != null) confirmButton.gameObject.SetActive(visible);
            if (cancelButton != null) cancelButton.gameObject.SetActive(visible);
        }

        /// <summary>Posisikan tombol Confirm/Cancel melayang di atas preview.</summary>
        public void RefreshFloatingButtons()
        {
            if (_preview == null || viewCamera == null || canvasRect == null) return;

            Vector3 above = _preview.transform.position + Vector3.up * 9.5f;
            Vector3 screen = viewCamera.WorldToScreenPoint(above);
            bool behind = screen.z < 0f;
            if (confirmButton != null) confirmButton.gameObject.SetActive(!behind);
            if (cancelButton != null) cancelButton.gameObject.SetActive(!behind);
            if (behind) return;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect, screen, viewCamera, out Vector2 local))
            {
                if (confirmButton != null)
                    confirmButton.GetComponent<RectTransform>().anchoredPosition =
                        local + new Vector2(-85f, 0f);
                if (cancelButton != null)
                    cancelButton.GetComponent<RectTransform>().anchoredPosition =
                        local + new Vector2(85f, 0f);
            }
        }

        /// <summary>Patch14: toast kecil Modern Sinaloa
        /// (panel obsidian, teks emas) di atas-tengah layar.</summary>
        void ShowLockedToast(string regionName)
        {
            if (_toastRoot == null)
            {
                var canvas = canvasRect != null
                    ? canvasRect.GetComponentInParent<Canvas>()
                    : FindFirstObjectByType<Canvas>();
                if (canvas == null) return;
                _toastRoot = new GameObject("ToastWilayahTerkunci");
                _toastRoot.transform.SetParent(canvas.transform,
                    false);
                var img = _toastRoot.AddComponent<Image>();
                img.color = new Color(0.07f, 0.08f, 0.10f, 0.92f);
                img.raycastTarget = false;
                var rt = _toastRoot.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -92f);
                rt.sizeDelta = new Vector2(640f, 54f);
                var tgo = new GameObject("TeksToast");
                tgo.transform.SetParent(_toastRoot.transform, false);
                _toastText = tgo.AddComponent<Text>();
                _toastText.font = Resources.GetBuiltinResource<Font>(
                    "LegacyRuntime.ttf");
                _toastText.fontSize = 26;
                _toastText.fontStyle = FontStyle.Bold;
                _toastText.alignment = TextAnchor.MiddleCenter;
                _toastText.color = new Color(0.83f, 0.65f, 0.29f);
                _toastText.raycastTarget = false;
                var trt = tgo.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(12f, 4f);
                trt.offsetMax = new Vector2(-12f, -4f);
            }
            _toastText.text = "Wilayah terkunci: " + regionName +
                " — buka region ini dulu untuk membangun.";
            _toastRoot.SetActive(true);
            _toastRoot.transform.SetAsLastSibling();
            _toastUntil = Time.unscaledTime + 2.6f;
        }

        static bool IsOverUI(int fingerId)
        {
            if (EventSystem.current == null) return false;
            return fingerId >= 0
                ? EventSystem.current.IsPointerOverGameObject(fingerId)
                : EventSystem.current.IsPointerOverGameObject();
        }

        static string GameplayBuildingId(GameObject building) =>
            "gameplay-building-" + building.GetInstanceID();

        static Material MakeGhostMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(shader);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }
    }
}
