using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>
    /// TAHAP 53: Pos Pemadam Kebakaran. Pabrik/lab yang
    /// kepanasan dan terbakar di dalam radius perlindungannya
    /// dipadamkan cepat oleh DisasterMoraleVassalSystem
    /// (kerusakan kecil, tanpa penutupan lama); tanpa pos ini
    /// kebakaran membakar lebih lama dan merusak berat.
    /// </summary>
    public class FireStationBuilding : BuildingBase
    {
        [Header("Pos Pemadam")]
        [Tooltip("Radius perlindungan kebakaran (unit dunia).")]
        public float protectionRadius = 70f;

        protected override string StatusText =>
            buildingName + LevelTag +
            "\n🚒 Radius padam: " +
            Mathf.RoundToInt(protectionRadius) +
            "\nKebakaran tertangani: " +
            (DisasterMoraleVassalSystem.Instance != null
                ? DisasterMoraleVassalSystem.Instance
                    .FiresContained : 0) + LieutenantTag;
    }
}
