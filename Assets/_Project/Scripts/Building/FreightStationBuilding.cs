using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>
    /// TAHAP 53: Stasiun Kereta Barang. Membuka kontrak
    /// penyelundupan kereta api: 10 ProcessedGoods dimuat ke
    /// gerbong dan dikirim keluar wilayah, dibayar uang kotor
    /// besar saat kereta tiba (dikelola
    /// DisasterMoraleVassalSystem).
    /// </summary>
    public class FreightStationBuilding : BuildingBase
    {
        protected override string StatusText =>
            buildingName + LevelTag +
            "\n🚂 Kontrak kereta: " +
            (DisasterMoraleVassalSystem.Instance != null
                ? DisasterMoraleVassalSystem.Instance
                    .TrainContracts : 0) +
            "\nHasil kereta: $" +
            (DisasterMoraleVassalSystem.Instance != null
                ? DisasterMoraleVassalSystem.Instance
                    .TrainRevenue.ToString("N0") : "0") +
            LieutenantTag;
    }
}
