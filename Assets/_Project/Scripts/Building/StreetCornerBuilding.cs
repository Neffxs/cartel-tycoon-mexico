using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>TAHAP 54: sudut jalan distribusi lokal.</summary>
    public class StreetCornerBuilding : BuildingBase
    {
        public int salePrice = 180;
        protected override string StatusText =>
            buildingName + LevelTag + "\n🌮 " + "Harga jual lokal: $" + salePrice +
            "/barang, terjual: " +
            (EndgameSmugglingSystem.Instance != null
                ? EndgameSmugglingSystem.Instance.StreetUnitsSold : 0) +
            LieutenantTag;
    }
}
