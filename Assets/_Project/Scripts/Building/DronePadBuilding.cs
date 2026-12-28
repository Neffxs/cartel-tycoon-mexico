using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>TAHAP 54: landasan drone kargo endgame.</summary>
    public class DronePadBuilding : BuildingBase
    {
        public int droneCapacity = 4;
        protected override string StatusText =>
            buildingName + LevelTag + "\n🛸 " + "Kapasitas drone: " + droneCapacity +
            " barang, penerbangan: " +
            (EndgameSmugglingSystem.Instance != null
                ? EndgameSmugglingSystem.Instance.DroneFlights : 0) +
            LieutenantTag;
    }
}
