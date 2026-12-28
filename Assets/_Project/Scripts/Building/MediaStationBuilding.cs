using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>TAHAP 54: stasiun media propaganda.</summary>
    public class MediaStationBuilding : BuildingBase
    {
        public float broadcastRadius = 90f;
        protected override string StatusText =>
            buildingName + LevelTag + "\n📡 " + "Radius siaran: " +
            Mathf.RoundToInt(broadcastRadius) +
            ", kampanye: " +
            (EndgameSmugglingSystem.Instance != null
                ? EndgameSmugglingSystem.Instance.MediaCampaigns : 0) +
            LieutenantTag;
    }
}
