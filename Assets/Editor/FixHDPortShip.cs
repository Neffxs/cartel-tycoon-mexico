using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class FixHDPortShip
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        foreach (var t in Object.FindObjectsByType<Transform>(
                     FindObjectsSortMode.None))
        {
            if (t.name == "ModelHD_Port")
            {
                t.localPosition = new Vector3(-72f, 0f, 6f);
                Debug.Log("HD_PORT_SHIP_FIXED world=" + t.position);
            }
            if (t.name == "KapalKargo")
                Debug.Log("HD_KAPAL world=" + t.position +
                          " local=" + t.localPosition +
                          " parent=" + t.parent.name +
                          " parentWorld=" + t.parent.position);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
