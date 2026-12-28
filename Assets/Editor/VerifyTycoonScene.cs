using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using GameTycoon.Building;
using GameTycoon.Camera;

/// <summary>Verifikasi scene Main: komponen ada, NavMesh bisa dilalui.</summary>
public static class VerifyTycoonScene
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var cam = Object.FindFirstObjectByType<Camera>();
        var iso = cam != null ? cam.GetComponent<MobileIsometricCamera>() : null;
        var ground = GameObject.Find("Ground");
        var surface = ground != null ? ground.GetComponent<NavMeshSurface>() : null;
        var placement = Object.FindFirstObjectByType<BuildingPlacementSystem>();

        // Daftarkan NavMesh ke sistem AI lalu uji jalur menyusuri ground.
        if (surface != null && surface.navMeshData != null)
            NavMesh.AddNavMeshData(surface.navMeshData);
        var path = new NavMeshPath();
        bool pathOk = NavMesh.CalculatePath(new Vector3(-20f, 0f, -20f),
                                            new Vector3(20f, 0f, 20f),
                                            NavMesh.AllAreas, path);
        bool sampleOk = NavMesh.SamplePosition(new Vector3(0f, 0f, 0f),
                                               out NavMeshHit hit, 2f, NavMesh.AllAreas);

        Debug.Log("VERIFY cam=" + (cam != null) +
                  " iso=" + (iso != null) +
                  " groundScale=" + (ground != null ? ground.transform.localScale.ToString() : "null") +
                  " surface=" + (surface != null) +
                  " navData=" + (surface != null && surface.navMeshData != null) +
                  " placement=" + (placement != null) +
                  " prefab=" + (placement != null && placement.buildingPrefab != null) +
                  " buttons=" + (placement != null && placement.confirmButton != null &&
                                 placement.cancelButton != null && placement.buildButton != null) +
                  " pathOk=" + pathOk + " pathStatus=" + path.status +
                  " corners=" + path.corners.Length +
                  " sampleOk=" + sampleOk + " samplePos=" + hit.position);
    }
}
