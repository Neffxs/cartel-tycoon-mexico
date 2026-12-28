using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Geser mesa yang menimpa 3 kota netral pada scene yang sudah ada.
public static class FixTahap89
{
    [MenuItem("GameTycoon/Fix Tahap 8-9")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var moves = new[]
        {
            (new Vector2(-205f, 190f), new Vector2(-386f, 190f)),
            (new Vector2(205f, 195f), new Vector2(386f, 250f)),
            (new Vector2(-205f, -195f), new Vector2(-386f, -195f)),
        };
        int moved = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name != "Mesa") continue;
            foreach (var (from, to) in moves)
                if (Vector2.Distance(new Vector2(t.position.x, t.position.z), from) < 2f)
                {
                    t.position = new Vector3(to.x, t.position.y, to.y);
                    moved++;
                    break;
                }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("FIX89 mesa_dipindah=" + moved);
    }
}
