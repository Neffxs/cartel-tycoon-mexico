using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;

namespace GameTycoon.Logistics
{
    /// <summary>Jenis pangkalan udara Tahap 24.</summary>
    public enum AirBaseKind { Airstrip = 0, Helipad = 1 }

    /// <summary>Muatan rute udara: barang bernilai tinggi / tas uang.</summary>
    public enum AirCargoKind { ProcessedGoods = 0, CashBags = 1 }

    /// <summary>
    /// Tahap 24: bangunan pangkalan udara (Smuggling Airstrip /
    /// Logistics Helipad). Punya buffer barang + brankas tas uang
    /// (CashVault) sendiri: muatan yang tiba dan belum ada gudang /
    /// Laundromat penerima di dekatnya menunggu di buffer ini dan
    /// diteruskan otomatis begitu penerima tersedia, atau diangkut
    /// lagi pada leg balik rute. Pesawat parkir di apron, helikopter
    /// di tengah pad.
    /// </summary>
    public class AirBaseBuilding : BuildingBase
    {
        [Header("Pangkalan Udara")]
        public AirBaseKind airKind = AirBaseKind.Airstrip;
        [Tooltip("Titik parkir pesawat/helikopter (lokal bangunan).")]
        public Vector3 padLocalOffset = Vector3.zero;
        [Tooltip("Arah hadap pesawat saat parkir (derajat yaw).")]
        public float parkedYaw = 90f;
        [Tooltip("Kapasitas buffer ProcessedGoods di pangkalan.")]
        public int bufferCapacity = 60;

        /// <summary>ProcessedGoods menunggu di buffer pangkalan.</summary>
        public int StoredGoodsBuffer { get; private set; }

        CashVault _vault;

        /// <summary>Brankas tas uang buffer pangkalan.</summary>
        public CashVault Vault
        {
            get
            {
                if (_vault == null) _vault = GetComponent<CashVault>();
                if (_vault == null)
                {
                    _vault = gameObject.AddComponent<CashVault>();
                    _vault.capacity = airKind == AirBaseKind.Airstrip
                        ? 12000 : 6000;
                    _vault.collectThreshold = _vault.capacity;
                }
                return _vault;
            }
        }

        public bool IsAirstrip => airKind == AirBaseKind.Airstrip;

        /// <summary>Titik parkir/landing pesawat di dunia.</summary>
        public Vector3 PadPoint =>
            transform.TransformPoint(padLocalOffset);

        /// <summary>Arah hadap parkir di dunia (derajat yaw).</summary>
        public float ParkedYawWorld =>
            transform.eulerAngles.y + parkedYaw;

        protected override string StatusText
        {
            get
            {
                string route = "";
                var sys = AirLogisticsSystem.Instance;
                if (sys != null)
                {
                    var r = sys.RouteFrom(this) ?? sys.RouteTo(this);
                    if (r != null)
                        route = "\nRute: " + r.StatusText;
                }
                return buildingName + LevelTag +
                    "\nBuffer: " + StoredGoodsBuffer + " barang" +
                    "\nBrankas: $" + Vault.Stored.ToString("N0") +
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

        /// <summary>Pulihkan buffer dari save JSON (Tahap 24).</summary>
        public void RestoreBuffer(int goods, int vaultStored)
        {
            StoredGoodsBuffer = Mathf.Clamp(goods, 0, bufferCapacity);
            Vault.RestoreStored(vaultStored);
        }
    }

}
