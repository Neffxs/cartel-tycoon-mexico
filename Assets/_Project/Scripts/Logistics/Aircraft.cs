using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;

namespace GameTycoon.Logistics
{
    /// <summary>
    /// Tahap 24: pesawat kargo / helikopter transport stylized.
    /// Komponen visual saja: baling-baling/rotor berputar sesuai
    /// throttle, muatan peti/tas uang tampil saat membawa, beacon
    /// berkedip. Pergerakan diatur AirLogisticsSystem.
    /// </summary>
    public class Aircraft : MonoBehaviour
    {
        [Header("Pesawat")]
        public AirBaseKind kind = AirBaseKind.Airstrip;
        public int capacityGoods = 12;
        public int capacityCash = 6000;
        public float cruiseSpeed = 58f;
        public float cruiseAltitude = 27f;
        [Tooltip("Biaya BBM dasar per leg (CleanCash).")]
        public int fuelBase = 140;
        [Tooltip("Biaya BBM per unit jarak per leg.")]
        public float fuelPerUnit = 1.4f;

        [Header("Visual")]
        public Transform[] spinners;
        public Vector3[] spinAxes;
        public float[] spinSpeeds;
        public GameObject goodsVisual;
        public GameObject cashVisual;
        public Transform beacon;

        float _time;

        public bool IsPlane => kind == AirBaseKind.Airstrip;

        /// <summary>Biaya BBM satu leg sejauh distance unit.</summary>
        public int FuelCost(float distance) =>
            Mathf.RoundToInt(fuelBase + fuelPerUnit * distance);

        /// <summary>Tampilkan muatan sesuai jenis + jumlah.</summary>
        public void SetCargoVisual(AirCargoKind cargo, int amount)
        {
            if (goodsVisual != null)
                goodsVisual.SetActive(
                    amount > 0 && cargo == AirCargoKind.ProcessedGoods);
            if (cashVisual != null)
                cashVisual.SetActive(
                    amount > 0 && cargo == AirCargoKind.CashBags);
        }

        /// <summary>Putar baling-baling/rotor + kedip beacon.</summary>
        public void TickVisual(float deltaTime, float throttle)
        {
            _time += deltaTime;
            if (spinners != null)
                for (int i = 0; i < spinners.Length; i++)
                {
                    if (spinners[i] == null) continue;
                    Vector3 axis = spinAxes != null && i < spinAxes.Length
                        ? spinAxes[i] : Vector3.up;
                    float speed = spinSpeeds != null &&
                                  i < spinSpeeds.Length
                        ? spinSpeeds[i] : 720f;
                    spinners[i].Rotate(axis,
                        speed * throttle * deltaTime, Space.Self);
                }
            if (beacon != null)
            {
                float s = 0.55f + 0.45f *
                    Mathf.Abs(Mathf.Sin(_time * 4.2f));
                beacon.localScale = Vector3.one * (0.34f * s);
            }
        }
    }

}
