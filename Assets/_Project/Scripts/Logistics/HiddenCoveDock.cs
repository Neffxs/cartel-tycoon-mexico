using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;

namespace GameTycoon.Logistics
{
    /// <summary>Jenis kapal penyelundupan laut Tahap 36.</summary>
    public enum SeaVesselKind { Speedboat = 0, NightCargoVessel = 1 }

    /// <summary>
    /// Tahap 36: Hidden Cove Dock, dermaga rahasia di teluk pesisir
    /// barat. Hanya sah dibangun di garis pantai (x &lt;= -350,
    /// ditegakkan BuildingPlacementSystem: ghost merah di darat),
    /// dermaga kayu menjorok ke laut dan kapal berlabuh di ujungnya.
    /// Punya buffer barang + brankas tas uang (CashVault) sendiri:
    /// hasil penjualan di perairan internasional masuk brankas ini
    /// sebagai DirtyCash fisik, lalu konvoi uang Tahap 18 menjemput
    /// tasnya ke Laundromat seperti brankas Export Dock.
    /// Pelabuhan/Export Dock lama tidak diubah.
    /// </summary>
    public class HiddenCoveDock : BuildingBase
    {
        [Header("Dermaga Rahasia")]
        [Tooltip("Titik labuh kapal (lokal bangunan, ke arah laut).")]
        public Vector3 berthLocalOffset = new Vector3(-26f, 0f, 0f);
        [Tooltip("Kapasitas buffer ProcessedGoods di dermaga.")]
        public int bufferCapacity = 80;

        /// <summary>ProcessedGoods menunggu di buffer dermaga.</summary>
        public int StoredGoodsBuffer { get; private set; }

        CashVault _vault;

        /// <summary>Brankas tas uang dermaga (dijemput konvoi).</summary>
        public CashVault Vault
        {
            get
            {
                if (_vault == null) _vault = GetComponent<CashVault>();
                if (_vault == null)
                {
                    _vault = gameObject.AddComponent<CashVault>();
                    _vault.capacity = 18000;
                    _vault.collectThreshold = 3000;
                }
                return _vault;
            }
        }

        /// <summary>Titik labuh kapal di dunia (di atas air).</summary>
        public Vector3 BerthPoint =>
            transform.TransformPoint(berthLocalOffset) +
            Vector3.up * SeaSmugglingSystem.WaterY;

        /// <summary>
        /// Titik rendezvous perairan internasional: jauh di laut
        /// barat (x=-520), sejajar dermaga. Di luar jangkauan patroli
        /// pantai, risiko deteksi jauh lebih rendah terutama malam.
        /// </summary>
        public Vector3 OffshorePoint => new Vector3(
            SeaSmugglingSystem.OffshoreX,
            SeaSmugglingSystem.WaterY,
            transform.position.z);

        protected override string StatusText
        {
            get
            {
                string route = "";
                var sys = SeaSmugglingSystem.Instance;
                if (sys != null)
                {
                    var r = sys.RouteFrom(this);
                    if (r != null)
                        route = "\nRute laut: " + r.StatusText;
                }
                return buildingName + LevelTag +
                    "\nBuffer: " + StoredGoodsBuffer + " barang" +
                    "\nBrankas: $" + Vault.Stored.ToString("N0") +
                    "/" + Vault.EffectiveCapacity.ToString("N0") +
                    (Vault.IsFull ? " PENUH!" : "") +
                    route + LieutenantTag;
            }
        }

        protected override void OnBuildingTick(float deltaTime) =>
            Vault.RefreshVisual();

        /// <summary>Masukkan barang ke buffer; kembalikan yang masuk.</summary>
        public int AddToBuffer(int amount)
        {
            int accepted = Mathf.Clamp(amount, 0,
                Mathf.Max(0, bufferCapacity - StoredGoodsBuffer));
            StoredGoodsBuffer += accepted;
            return accepted;
        }

        /// <summary>Ambil barang dari buffer (jumlah nyata).</summary>
        public int TakeFromBuffer(int amount)
        {
            int taken = Mathf.Clamp(amount, 0, StoredGoodsBuffer);
            StoredGoodsBuffer -= taken;
            return taken;
        }

        /// <summary>Pulihkan buffer + brankas dari save JSON.</summary>
        public void RestoreBuffer(int goods, int vaultStored)
        {
            StoredGoodsBuffer = Mathf.Clamp(goods, 0, bufferCapacity);
            Vault.RestoreStored(vaultStored);
        }
    }
}
