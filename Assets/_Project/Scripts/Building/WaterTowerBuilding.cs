using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>
    /// TAHAP 53: Menara Air. Farm di dalam radiusnya tetap
    /// berproduksi normal saat peristiwa kekeringan (disiram
    /// dari menara); farm tanpa menara air melambat drastis
    /// selama kekeringan berlangsung.
    /// </summary>
    public class WaterTowerBuilding : BuildingBase
    {
        [Header("Menara Air")]
        [Tooltip("Radius irigasi kekeringan (unit dunia).")]
        public float protectionRadius = 70f;

        protected override string StatusText =>
            buildingName + LevelTag +
            "\n💧 Radius irigasi: " +
            Mathf.RoundToInt(protectionRadius) +
            "\nKekeringan dilewati: " +
            (DisasterMoraleVassalSystem.Instance != null
                ? DisasterMoraleVassalSystem.Instance
                    .DroughtsSeen : 0) + LieutenantTag;
    }
}
