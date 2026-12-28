using System.Collections.Generic;
using UnityEngine;

namespace GameTycoon.Building
{
    /// <summary>
    /// Brankas tas uang fisik (Tahap 18): DirtyCash tidak lagi muncul
    /// instan di saldo global, tetapi menumpuk sebagai tas uang yang
    /// terlihat di bangunan penghasil uang (Export Dock) sampai batas
    /// brankas. Kurir / Van Uang Lapis Baja mengambil tas dari brankas
    /// yang sudah mencapai ambang jemput dan mengantarnya ke brankas
    /// Laundromat; uang baru bisa dicuci setelah tas tiba di sana.
    /// Satu tas terlihat = bagValue dolar (maks maxVisibleBags tas).
    /// </summary>
    public class CashVault : MonoBehaviour
    {
        [Header("Brankas Tas Uang (Tahap 18)")]
        [Tooltip("Batas DirtyCash fisik di brankas (Lv1; naik per level).")]
        public int capacity = 6000;
        [Tooltip("Ambang jemput: konvoi datang bila isi >= nilai ini.")]
        public int collectThreshold = 1500;
        [Tooltip("Nilai dolar satu tas uang terlihat.")]
        public int bagValue = 500;
        public int maxVisibleBags = 12;
        [Tooltip("Posisi tumpukan tas lokal; (0,0,0) = otomatis di " +
                 "sudut depan footprint bangunan.")]
        public Vector3 bagAnchor = Vector3.zero;

        /// <summary>DirtyCash fisik yang sedang tersimpan di brankas.</summary>
        public int Stored { get; private set; }

        BuildingBase _building;
        BuildingBase Building =>
            _building != null ? _building
                              : (_building = GetComponent<BuildingBase>());

        /// <summary>Kapasitas efektif (pengali level bangunan).</summary>
        public int EffectiveCapacity => Mathf.RoundToInt(capacity *
            (Building != null ? Building.LevelCapacityMultiplier : 1f));

        public int FreeSpace => Mathf.Max(0, EffectiveCapacity - Stored);
        public bool IsFull => FreeSpace <= 0;
        /// <summary>Isi sudah mencapai ambang jemput konvoi uang.</summary>
        public bool NeedsCollection => Stored >= collectThreshold;
        /// <summary>Jumlah tas terlihat untuk isi sekarang.</summary>
        public int BagCount => Stored <= 0 ? 0
            : Mathf.Min(maxVisibleBags,
                        Mathf.CeilToInt(Stored / (float)bagValue));

        Transform _visualRoot;
        readonly List<GameObject> _bags = new List<GameObject>();
        TextMesh _signText;
        static Material _bagMaterial, _bagBandMaterial, _palletMaterial,
                        _signMaterial;

        /// <summary>
        /// Masukkan DirtyCash fisik ke brankas (dijepit batas brankas).
        /// Mengembalikan jumlah yang benar-benar masuk.
        /// </summary>
        public int AddCash(int amount)
        {
            if (amount <= 0) return 0;
            int added = Mathf.Min(amount, FreeSpace);
            Stored += added;
            RefreshVisual();
            return added;
        }

        /// <summary>Ambil tas uang dari brankas (konvoi). Return diambil.</summary>
        public int TakeCash(int maxAmount)
        {
            int taken = Mathf.Clamp(maxAmount, 0, Stored);
            Stored -= taken;
            RefreshVisual();
            return taken;
        }

        /// <summary>Tahap 18: pulihkan isi brankas dari save JSON.</summary>
        public void RestoreStored(int amount)
        {
            Stored = Mathf.Clamp(amount, 0, EffectiveCapacity);
            RefreshVisual();
        }

        // ---------------------------------------------------------- visual
        /// <summary>
        /// Bangun/segarkan tumpukan tas uang terlihat. Aman dipanggil
        /// berulang (preview edit-mode maupun play mode).
        /// </summary>
        public void RefreshVisual()
        {
            EnsureVisual();
            int bags = BagCount;
            for (int i = 0; i < _bags.Count; i++)
                if (_bags[i] != null)
                    _bags[i].SetActive(i < bags);
            if (_visualRoot != null)
                _visualRoot.gameObject.SetActive(Stored > 0);
            if (_signText != null)
            {
                _signText.text = IsFull
                    ? "BRANKAS PENUH!"
                    : "BRANKAS $" + Stored.ToString("N0");
                _signText.color = IsFull
                    ? new Color(1f, 0.35f, 0.25f)
                    : new Color(0.65f, 0.95f, 0.55f);
            }
        }

        void EnsureVisual()
        {
            if (_visualRoot != null) return;
            EnsureMaterials();

            Vector3 anchor = bagAnchor;
            if (anchor == Vector3.zero)
            {
                Vector2 fp = Building != null
                    ? Building.footprint : new Vector2(10f, 10f);
                // Sudut depan-kiri apron, di dalam footprint.
                anchor = new Vector3(-fp.x * 0.5f + 1.9f, 0f,
                                     -fp.y * 0.5f + 1.6f);
            }

            var root = new GameObject("BrankasTasUang");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = anchor;
            _visualRoot = root.transform;

            // Palet kayu alas tumpukan.
            var pallet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pallet.name = "PaletBrankas";
            pallet.transform.SetParent(root.transform, false);
            pallet.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            pallet.transform.localScale = new Vector3(3.4f, 0.24f, 2.6f);
            pallet.GetComponent<Renderer>().sharedMaterial = _palletMaterial;
            StripCollider(pallet);

            // Tas: badan gembung hijau zaitun + leher terikat + pita
            // emas. Susunan 3x2 dua lapis = 12 tas terlihat.
            for (int i = 0; i < maxVisibleBags; i++)
            {
                int layer = i / 6;
                int slot = i % 6;
                float x = -1.05f + (slot % 3) * 1.05f;
                float z = -0.55f + (slot / 3) * 1.1f;
                float y = 0.24f + layer * 0.78f;
                var bag = new GameObject("TasUang_" + (i + 1));
                bag.transform.SetParent(root.transform, false);
                bag.transform.localPosition = new Vector3(x, y, z);
                bag.transform.localRotation =
                    Quaternion.Euler(0f, (i * 37) % 50 - 25f, 0f);

                var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                body.name = "BadanTas";
                body.transform.SetParent(bag.transform, false);
                body.transform.localPosition = new Vector3(0f, 0.36f, 0f);
                body.transform.localScale = new Vector3(0.95f, 0.78f, 0.95f);
                body.GetComponent<Renderer>().sharedMaterial = _bagMaterial;
                StripCollider(body);

                var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                band.name = "PitaTas";
                band.transform.SetParent(bag.transform, false);
                band.transform.localPosition = new Vector3(0f, 0.38f, 0f);
                band.transform.localScale = new Vector3(0.99f, 0.10f, 0.99f);
                band.GetComponent<Renderer>().sharedMaterial =
                    _bagBandMaterial;
                StripCollider(band);

                var neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                neck.name = "LeherTas";
                neck.transform.SetParent(bag.transform, false);
                neck.transform.localPosition = new Vector3(0f, 0.82f, 0f);
                neck.transform.localScale = new Vector3(0.34f, 0.16f, 0.34f);
                neck.GetComponent<Renderer>().sharedMaterial =
                    _bagBandMaterial;
                StripCollider(neck);

                bag.SetActive(false);
                _bags.Add(bag);
            }

            // Papan BRANKAS $ di belakang tumpukan, menghadap depan (-Z).
            var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign.name = "PapanBrankas";
            sign.transform.SetParent(root.transform, false);
            sign.transform.localPosition = new Vector3(0f, 2.15f, 1.05f);
            sign.transform.localScale = new Vector3(3.6f, 0.85f, 0.14f);
            sign.GetComponent<Renderer>().sharedMaterial = _signMaterial;
            StripCollider(sign);
            foreach (float sx in new[] { -1.5f, 1.5f })
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = "TiangPapanBrankas";
                post.transform.SetParent(root.transform, false);
                post.transform.localPosition = new Vector3(sx, 1f, 1.05f);
                post.transform.localScale = new Vector3(0.16f, 2f, 0.16f);
                post.GetComponent<Renderer>().sharedMaterial =
                    _palletMaterial;
                StripCollider(post);
            }
            var textGo = new GameObject("TeksBrankas");
            textGo.transform.SetParent(root.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 2.15f, 0.95f);
            // Rotasi 0: muka TextMesh terbaca benar dari selatan (-Z),
            // sama seperti papan nama BuildingKit.Sign.
            textGo.transform.localRotation = Quaternion.identity;
            _signText = textGo.AddComponent<TextMesh>();
            _signText.fontSize = 64;
            _signText.characterSize = 0.055f;
            _signText.anchor = TextAnchor.MiddleCenter;
            _signText.alignment = TextAlignment.Center;
            _signText.fontStyle = FontStyle.Bold;
            _signText.color = new Color(0.65f, 0.95f, 0.55f);

            root.SetActive(Stored > 0);
        }

        static void EnsureMaterials()
        {
            if (_bagMaterial != null) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            _bagMaterial = new Material(shader);
            _bagMaterial.SetColor("_BaseColor",
                new Color(0.30f, 0.45f, 0.20f)); // hijau uang zaitun
            _bagBandMaterial = new Material(shader);
            _bagBandMaterial.SetColor("_BaseColor",
                new Color(0.85f, 0.65f, 0.15f)); // pita emas
            _bagBandMaterial.SetFloat("_Metallic", 0.4f);
            _palletMaterial = new Material(shader);
            _palletMaterial.SetColor("_BaseColor",
                new Color(0.45f, 0.32f, 0.18f));
            _signMaterial = new Material(shader);
            _signMaterial.SetColor("_BaseColor",
                new Color(0.10f, 0.16f, 0.10f));
        }

        static void StripCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
    }
}
