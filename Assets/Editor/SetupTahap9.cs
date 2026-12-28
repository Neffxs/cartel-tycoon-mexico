using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Camera;

/// <summary>
/// TAHAP 9: RoadPlacementSystem + tombol Build Road (JALAN $40 /
/// ASPAL $100) di toolbar bawah. Tile jalan dibuat pemain saat drag;
/// NavMesh area cost jalan rendah, kurir 2x di aspal.
/// Batchmode: -executeMethod SetupTahap9.Run
/// </summary>
public static class SetupTahap9
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 9")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var canvas = Object.FindFirstObjectByType<Canvas>();
        var placement = Object.FindFirstObjectByType<BuildingPlacementSystem>();
        var cam = Object.FindFirstObjectByType<Camera>();
        if (canvas == null || placement == null || cam == null)
        {
            Debug.LogError("TAHAP9_GAGAL canvas/placement/camera hilang");
            return;
        }

        var roads = Object.FindFirstObjectByType<RoadPlacementSystem>();
        if (roads == null)
        {
            var go = new GameObject("RoadPlacementSystem");
            roads = go.AddComponent<RoadPlacementSystem>();
        }
        roads.isoCamera = cam.GetComponent<MobileIsometricCamera>();
        roads.viewCamera = cam;
        roads.placement = placement;
        roads.dirtCost = 40;
        roads.asphaltCost = 100;

        roads.dirtRoadButton = EnsureButton(canvas.transform, "TombolJalanTanah",
            "JALAN ($40)", new Color(0.45f, 0.32f, 0.18f),
            new Vector2(-320f, 64f));
        roads.asphaltRoadButton = EnsureButton(canvas.transform, "TombolJalanAspal",
            "ASPAL ($100)", new Color(0.30f, 0.30f, 0.34f),
            new Vector2(0f, 64f));
        // BANGUN digeser agar tidak bertumpuk tombol jalan/truck.
        Transform bangun = canvas.transform.Find("TombolBangun");
        if (bangun != null)
            bangun.GetComponent<RectTransform>().anchoredPosition =
                new Vector2(0f, 150f);
        // Tombol pilihan bangunan naik di atas toolbar jalan.
        foreach (string n in new[] { "TombolPilihFARM", "TombolPilihLAB",
                                     "TombolPilihGUDANG", "TombolPilihLAUNDRY",
                                     "TombolPilihEXPORT" })
        {
            Transform b = canvas.transform.Find(n);
            if (b != null)
            {
                var rect = b.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 232f);
            }
        }
        roads.Init();
        EditorUtility.SetDirty(roads);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("TAHAP9_OK saved=" + saved +
                  " dirtCost=" + roads.dirtCost +
                  " asphaltCost=" + roads.asphaltCost +
                  " areaDirt=" + RoadNetwork.DirtArea +
                  " areaAsphalt=" + RoadNetwork.AsphaltArea);
    }

    static Button EnsureButton(Transform parent, string name, string label,
                               Color color, Vector2 pos)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing.GetComponent<Button>();
        Button button = SetupTahap8.MakeToolbarButton(parent, name, label,
                                                      color, pos);
        var roads = Object.FindFirstObjectByType<RoadPlacementSystem>();
        if (name == "TombolJalanTanah")
            UnityEventTools.AddVoidPersistentListener(
                button.onClick, roads.ToggleDirtRoad);
        else
            UnityEventTools.AddVoidPersistentListener(
                button.onClick, roads.ToggleAsphaltRoad);
        return button;
    }
}
