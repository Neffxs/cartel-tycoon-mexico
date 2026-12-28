using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

/// <summary>
/// Investigasi FIX3: replikasi layout perekam Fix89Finish.Record
/// (4 bangunan + jalan aspal berbelok) tanpa render frame, tick
/// dunia+armada 70 detik simulasi, tangkap log [Courier] untuk
/// klasifikasi A/B/C sesuai instruksi Dixky.
/// </summary>
public static class Fix3Investigate
{
    static readonly Vector3[] Layout =
    {
        new Vector3(-118f, 0f, 14f), new Vector3(-102f, 0f, 16f),
        new Vector3(-84f, 0f, 15f),  new Vector3(-92f, 0f, -12f),
    };
    static readonly int[] OptionIndex = { 0, 1, 2, 4 }; // Farm Lab Gudang Export

    public static void Run()
    {
        var logs = new List<string>();
        void Capture(string condition, string stack, LogType type)
        {
            if (condition.Contains("[Courier]") || condition.Contains("[TRUCK]"))
                logs.Add(condition);
        }
        Application.logMessageReceived += Capture;
        try
        {
            RoadNetwork.Clear();
            var rig = PreviewKit.Open("fix3-investigasi");
            var roads = Object.FindFirstObjectByType<RoadPlacementSystem>();
            roads.Init();
            var fleet = Object.FindFirstObjectByType<CourierFleet>();
            if (fleet != null) fleet.EnsureSpawned();
            var queue = typeof(RoadPlacementSystem).GetMethod(
                "Queue", BindingFlags.NonPublic | BindingFlags.Instance);

            // Kamera seperti perekam (label butuh kamera valid).
            rig.Iso.SetDesired(new Vector3(-100f, 0f, 0f), 45f, 48f);
            rig.Iso.SnapToDesired();

            int placed = 0;
            float nextPlace = 0.8f;
            bool roadBuilt = false;
            Vector3[] asphaltPath =
            {
                new Vector3(-114f, 0f, 2f), new Vector3(-100f, 0f, 2f),
                new Vector3(-100f, 0f, -4f), new Vector3(-88f, 0f, -4f),
            };

            const float duration = 70f;
            int frames = Mathf.RoundToInt(duration * PreviewKit.Fps);
            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)PreviewKit.Fps;
                float dt = 1f / PreviewKit.Fps;

                if (placed < Layout.Length && t >= nextPlace)
                {
                    rig.Placement.StartPlacement(
                        rig.Placement.buildingOptions[OptionIndex[placed]]);
                    rig.Placement.MovePreviewTo(Layout[placed]);
                    rig.Placement.ConfirmPlacement();
                    placed++;
                    nextPlace = t + 1.0f;
                }
                if (!roadBuilt && t >= 5.2f)
                {
                    roadBuilt = true;
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    // Drag menyusuri path dalam langkah kecil (seperti perekam).
                    for (int s = 0; s <= 90; s++)
                        queue.Invoke(roads, new object[]
                            { AlongPath(asphaltPath, s / 90f) });
                    roads.ConfirmPending();
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    Debug.Log("[FIX3-INVESTIGASI] jalan terbangun tiles=" +
                              RoadNetwork.TileCount);
                }

                PreviewKit.TickWorld(rig, dt);
                if (fleet != null && t >= 6f) fleet.Tick(dt);
            }

            // Ringkasan keadaan akhir.
            foreach (BuildingBase b in rig.Economy.Buildings)
            {
                string extra = "";
                if (b is ProductionBuilding p)
                    extra = " goods=" + p.StoredGoods + " input=" + p.StoredInput;
                else if (b is WarehouseBuilding w)
                    extra = " raw=" + w.StoredRaw + " proc=" + w.StoredProcessed;
                Debug.Log("[FIX3-INVESTIGASI] bangunan " + b.buildingName +
                          " pos=" + b.transform.position +
                          " dock=" + b.DockPoint(Vector3.zero, rig.Economy.Buildings) +
                          extra);
            }
            if (fleet != null)
                foreach (CourierVehicle c in fleet.Couriers)
                    Debug.Log("[FIX3-INVESTIGASI] truk " + c.name +
                              " pos=" + c.transform.position +
                              " state=" + c.CurrentState +
                              " status=" + c.StatusText +
                              " trip=" + c.TripsCompleted +
                              " jarak=" + c.DistanceTravelled.ToString("F1"));

            int countA = 0, countB = 0, countTruck = 0, countOther = 0;
            foreach (string l in logs)
            {
                if (l.Contains("Tidak ada jalan di dekat start/goal")) countA++;
                else if (l.Contains("Jalan tidak tersambung")) countB++;
                else if (l.Contains("[TRUCK]")) countTruck++;
                else countOther++;
            }
            string hasil = countTruck > 0 ? "OK(truk jalan)" :
                           countA > 0 ? "A" : countB > 0 ? "B" : "C";
            Debug.Log("[FIX3-INVESTIGASI] hasil = " + hasil +
                      " logA=" + countA + " logB=" + countB +
                      " logTruck=" + countTruck + " logLain=" + countOther +
                      " tripTotal=" + (fleet != null ? fleet.TotalTrips : 0) +
                      " clean=" + rig.Economy.CleanCash +
                      " dirty=" + rig.Economy.DirtyCash);
            var seen = new HashSet<string>();
            foreach (string l in logs.ToArray())
                if (seen.Add(l))
                    Debug.Log("[FIX3-INVESTIGASI] log unik: " + l);
            // FIX2: Farm utuh di frame dengan framing baru perekam?
            rig.Iso.SetDesired(new Vector3(-104f, 0f, 2f), 45f, 62f);
            rig.Iso.SnapToDesired();
            rig.Cam.Render();
            foreach (BuildingBase b in rig.Economy.Buildings)
            {
                Vector3 sp = rig.Cam.WorldToScreenPoint(b.transform.position);
                var label = b.transform.Find("LabelBangunan");
                Debug.Log("[FIX3-INVESTIGASI] layar " + b.buildingName +
                          " x=" + sp.x.ToString("F0") + "/" + rig.Cam.pixelWidth +
                          " y=" + sp.y.ToString("F0") + "/" + rig.Cam.pixelHeight +
                          " labelChild=" + (label != null) +
                          " labelY=" + (label != null
                              ? label.localPosition.y.ToString("F1") : "-") +
                          " labelAktif=" + (label != null && label.gameObject.activeSelf));
            }
            PreviewKit.Close(rig);
        }
        finally
        {
            Application.logMessageReceived -= Capture;
        }
    }

    static Vector3 AlongPath(Vector3[] path, float f)
    {
        float total = 0f;
        for (int i = 1; i < path.Length; i++)
            total += Vector3.Distance(path[i - 1], path[i]);
        float d = Mathf.Clamp01(f) * total;
        for (int i = 1; i < path.Length; i++)
        {
            float seg = Vector3.Distance(path[i - 1], path[i]);
            if (d <= seg)
                return Vector3.Lerp(path[i - 1], path[i], seg <= 0f ? 0f : d / seg);
            d -= seg;
        }
        return path[path.Length - 1];
    }
}
