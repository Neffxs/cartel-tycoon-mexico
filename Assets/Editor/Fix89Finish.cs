using System.Collections;
using System.IO;
using System.Reflection;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Logistics;

/// <summary>
/// Penyelesaian Fix Tahap 8-9: bake ulang NavMesh, ringkas HUD jadi
/// maksimal dua baris (statistik atas + toolbar bawah), perekam tes
/// drag jalan PASANG/BATAL + truk mengikuti jalan berbelok, dan
/// screenshot tiga kota netral. Tidak menjalankan setup tahap lain.
/// </summary>
public static class Fix89Finish
{
    public static void BakeCompact()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        int baked = 0;
        foreach (var s in Object.FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None))
        {
            s.BuildNavMesh();
            baked++;
        }

        // Baris 1: statistik sebaris di panel atas.
        var panel = Find("HUDPanel").GetComponent<RectTransform>();
        panel.sizeDelta = new Vector2(1240f, panel.sizeDelta.y);
        SetRect("CleanCash", new Vector2(16f, -9f), new Vector2(320f, 36f));
        SetRect("DirtyCash", new Vector2(340f, -9f), new Vector2(320f, 36f));
        SetRect("Heat", new Vector2(670f, -9f), new Vector2(240f, 36f));
        // HeatBar 860..1220 di dalam 1280, tidak terpotong kanan.
        SetRect("HeatBarBg", new Vector2(860f, -20f), new Vector2(360f, 14f));
        int papanDipindah = MoveTownSigns();

        // Baris 2: semua tombol toolbar sebaris di bawah.
        string[] toolbar =
        {
            "TombolPilihFARM", "TombolPilihLAB", "TombolPilihGUDANG",
            "TombolPilihLAUNDRY", "TombolPilihEXPORT", "TombolJalanTanah",
            "TombolJalanAspal", "TombolTruck", "TombolBangun",
        };
        for (int i = 0; i < toolbar.Length; i++)
        {
            var go = Find(toolbar[i]);
            if (go == null) continue;
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            r.anchoredPosition = new Vector2(-562f + i * 138f, 48f);
            r.sizeDelta = new Vector2(130f, 64f);
            var label = go.GetComponentInChildren<Text>();
            if (label != null) label.fontSize = 20;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("FIX89FINISH baked=" + baked + " saved=" + saved +
                  " hudBaris=2 toolbar=" + toolbar.Length +
                  " papanKotaDipindah=" + papanDipindah);
    }

    /// <summary>Papan nama kota netral keluar ring rumah ke z=-48.</summary>
    static int MoveTownSigns()
    {
        int moved = 0;
        foreach (string townName in new[]
                 { "Frontera Oeste", "Mesa Alta", "Bahia del Sur",
                   "Llanos del Centro" })
        {
            var town = Find("Landmark_NeutralTown_" + townName);
            if (town == null) continue;
            foreach (Transform child in town.transform)
            {
                if (child.name == "TiangPapan" ||
                    child.name.StartsWith("Papan_") ||
                    child.name.StartsWith("Teks_"))
                {
                    var lp = child.localPosition;
                    if (Mathf.Abs(lp.z + 48f) > 0.01f)
                    {
                        child.localPosition = new Vector3(lp.x, lp.y, -48f);
                        moved++;
                    }
                }
            }
        }
        return moved;
    }

    static GameObject Find(string name)
    {
        foreach (var t in Object.FindObjectsByType<Transform>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == name) return t.gameObject;
        return null;
    }

    static void SetRect(string name, Vector2 pos, Vector2 size)
    {
        var go = Find(name);
        if (go == null) return;
        var r = go.GetComponent<RectTransform>();
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    // ------------------------------------------------------------ perekam
    const float Duration = 38f;
    static readonly Vector3[] Layout =
    {
        new Vector3(-118f, 0f, 14f), new Vector3(-102f, 0f, 16f),
        new Vector3(-84f, 0f, 15f),  new Vector3(-92f, 0f, -12f),
    };
    static readonly int[] OptionIndex = { 0, 1, 2, 4 }; // Farm Lab Gudang Export

    public static void Record()
    {
        RoadNetwork.Clear();
        var rig = PreviewKit.Open("fix89");
        rig.Stats.gameObject.SetActive(false);
        var labelRect = rig.Label.GetComponent<RectTransform>();
        labelRect.anchoredPosition = new Vector2(24f, 95f);
        labelRect.sizeDelta = new Vector2(1230f, 40f);
        rig.Label.fontSize = 26;

        var roads = Object.FindFirstObjectByType<RoadPlacementSystem>();
        roads.Init();
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        if (fleet != null) fleet.EnsureSpawned();
        var culling = Object.FindFirstObjectByType<GameTycoon.Core.PropCullingManager>();
        var queue = typeof(RoadPlacementSystem).GetMethod(
            "Queue", BindingFlags.NonPublic | BindingFlags.Instance);
        var pendingField = typeof(RoadPlacementSystem).GetField(
            "_pending", BindingFlags.NonPublic | BindingFlags.Instance);
        int Pending() => ((IDictionary)pendingField.GetValue(roads)).Count;

        float[] kt = { 0f, 14f, 38f };
        // FIX2 kamera custom: target digeser barat + zoom dilonggarkan
        // agar Farm (-118) tidak terpotong tepi kiri frame.
        Vector3[] targets =
        {
            new Vector3(-104f, 0f, 2f), new Vector3(-103f, 0f, 0f),
            new Vector3(-101f, 0f, 0f),
        };
        float[] yaws = { 45f, 45f, 42f };
        float[] zooms = { 62f, 56f, 46f };
        rig.Iso.smoothing = 7f;
        rig.Iso.SetDesired(targets[0], yaws[0], zooms[0]);
        rig.Iso.SnapToDesired();

        // Jalan aspal berbelok (Z) yang di-drag sebagai pending.
        Vector3[] asphaltPath =
        {
            new Vector3(-114f, 0f, 2f), new Vector3(-100f, 0f, 2f),
            new Vector3(-100f, 0f, -4f), new Vector3(-88f, 0f, -4f),
        };
        Vector3[] dirtPath =
        {
            new Vector3(-100f, 0f, 4f), new Vector3(-100f, 0f, 10f),
        };

        int placed = 0;
        float nextPlace = 0.8f;
        int tilesAfterPasang = -1, tilesAfterBatal = -1, pendingMax = 0;
        bool overlapChecked = false, buttonsOverlapHud = true;
        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;
            PreviewKit.CameraAt(rig, t, kt, targets, yaws, zooms, dt);
            if (culling != null && i % 15 == 0) culling.Refresh();

            if (placed < Layout.Length && t >= nextPlace)
            {
                rig.Placement.StartPlacement(
                    rig.Placement.buildingOptions[OptionIndex[placed]]);
                rig.Placement.MovePreviewTo(Layout[placed]);
                rig.Placement.ConfirmPlacement();
                placed++;
                nextPlace = t + 1.0f;
            }

            if (t >= 5f && t < 5.1f)
                roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
            if (t >= 5.2f && t <= 8.2f)
            {
                queue.Invoke(roads, new object[] { AlongPath(asphaltPath, (t - 5.2f) / 3f) });
                pendingMax = Mathf.Max(pendingMax, Pending());
                rig.Label.text = "Drag jalan aspal berbelok... pending " + Pending() + " tile";
            }
            if (!overlapChecked && t >= 8.4f)
            {
                overlapChecked = true;
                buttonsOverlapHud = ButtonsOverlapHud();
                rig.Label.text = "PASANG / BATAL tidak menumpuk HUD: " + !buttonsOverlapHud;
                Debug.Log("FIX89TEST pending=" + Pending() +
                          " tombolMenumpukHUD=" + buttonsOverlapHud);
            }
            if (t >= 9.2f && tilesAfterPasang < 0)
            {
                ClickButton("TombolJalanPASANG");
                tilesAfterPasang = RoadNetwork.TileCount;
                rig.Label.text = "PASANG: jalan terbangun " + tilesAfterPasang + " tile";
                Debug.Log("FIX89TEST sesudahPasang tiles=" + tilesAfterPasang +
                          " pending=" + Pending() + " clean=" + rig.Economy.CleanCash);
            }
            if (t >= 11f && t < 11.1f)
                roads.SetRoadMode(RoadNetwork.RoadKind.Dirt, true);
            if (t >= 11.2f && t <= 13.2f)
            {
                queue.Invoke(roads, new object[] { AlongPath(dirtPath, (t - 11.2f) / 2f) });
                rig.Label.text = "Drag cabang jalan tanah... pending " + Pending() + " tile";
            }
            if (t >= 14.2f && tilesAfterBatal < 0)
            {
                ClickButton("TombolJalanBATAL");
                tilesAfterBatal = RoadNetwork.TileCount;
                roads.SetRoadMode(RoadNetwork.RoadKind.Dirt, false);
                rig.Label.text = "BATAL: pending dibuang, tile tetap " + tilesAfterBatal;
                Debug.Log("FIX89TEST sesudahBatal tiles=" + tilesAfterBatal +
                          " pending=" + Pending());
            }
            if (t >= 16f)
                rig.Label.text = "Truk kurir mengikuti jalan berbelok";

            PreviewKit.TickWorld(rig, dt);
            if (fleet != null && t >= 6f) fleet.Tick(dt);
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);
        Debug.Log("RECORD_FIX89_OK frames=" + frames +
                  " bangunan=" + rig.Economy.Buildings.Count +
                  " pendingMax=" + pendingMax +
                  " tilesPasang=" + tilesAfterPasang +
                  " tilesBatal=" + tilesAfterBatal +
                  " tombolMenumpukHUD=" + buttonsOverlapHud +
                  " trip=" + (fleet != null ? fleet.TotalTrips : 0) +
                  " clean=" + rig.Economy.CleanCash +
                  " dirty=" + rig.Economy.DirtyCash);
    }

    static Vector3 AlongPath(Vector3[] path, float f)
    {
        float total = 0f;
        for (int i = 1; i < path.Length; i++) total += Vector3.Distance(path[i - 1], path[i]);
        float d = Mathf.Clamp01(f) * total;
        for (int i = 1; i < path.Length; i++)
        {
            float seg = Vector3.Distance(path[i - 1], path[i]);
            if (d <= seg) return Vector3.Lerp(path[i - 1], path[i], seg <= 0f ? 0f : d / seg);
            d -= seg;
        }
        return path[path.Length - 1];
    }

    static void ClickButton(string name)
    {
        var go = Find(name);
        if (go != null) go.GetComponent<Button>().onClick.Invoke();
        else Debug.LogWarning("FIX89TEST tombol tidak ketemu: " + name);
    }

    static bool ButtonsOverlapHud()
    {
        // Semua tombol memakai anchor bawah-tengah; bandingkan rect
        // anchored PASANG/BATAL terhadap baris toolbar (y 16..80) dan
        // panel statistik atas (anchor atas, jauh di atas).
        foreach (string name in new[] { "TombolJalanPASANG", "TombolJalanBATAL" })
        {
            var go = Find(name);
            if (go == null || !go.activeSelf) return true;
            var r = go.GetComponent<RectTransform>();
            float bottom = r.anchoredPosition.y - r.sizeDelta.y * 0.5f;
            float top = r.anchoredPosition.y + r.sizeDelta.y * 0.5f;
            Debug.Log("FIX89TEST " + name + " pos=" + r.anchoredPosition +
                      " yRange=" + bottom + ".." + top);
            if (bottom < 88f) return true; // menimpa baris toolbar bawah
        }
        return false;
    }

    // ------------------------------------------------- screenshot kota
    public static void Towns()
    {
        var rig = PreviewKit.Open("fix89-kota");
        rig.Label.text = "";
        rig.Stats.gameObject.SetActive(false);
        var culling = Object.FindFirstObjectByType<GameTycoon.Core.PropCullingManager>();
        string outDir = System.Environment.GetFolderPath(
                            System.Environment.SpecialFolder.UserProfile)
                        + "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(outDir);
        var towns = new[]
        {
            ("Frontera Oeste", new Vector3(-197f, 0f, 197f)),
            ("Mesa Alta", new Vector3(197f, 0f, 197f)),
            ("Bahia del Sur", new Vector3(-197f, 0f, -197f)),
        };
        for (int i = 0; i < towns.Length; i++)
        {
            rig.Iso.SetDesired(towns[i].Item2, 45f, 70f);
            rig.Iso.SnapToDesired();
            if (culling != null) culling.Refresh();
            PreviewKit.TickWorld(rig, 0f);
            rig.Cam.Render(); // pemanasan: bayangan/culling settle
            Canvas.ForceUpdateCanvases();
            rig.Cam.Render();
            RenderTexture.active = rig.Rt;
            var tex = new Texture2D(PreviewKit.Width, PreviewKit.Height,
                                    TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, PreviewKit.Width, PreviewKit.Height), 0, 0);
            tex.Apply();
            string path = Path.Combine(outDir, "kota-netral-" + (i + 1) + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            RenderTexture.active = null;
            Debug.Log("FIX89KOTA " + towns[i].Item1 + " -> " + path);
        }
        PreviewKit.Close(rig);
    }
}
