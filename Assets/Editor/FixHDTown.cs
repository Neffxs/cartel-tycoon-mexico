using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class FixHDTown
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        int n = 0;
        foreach (var lm in Object.FindObjectsByType<Transform>(
                     FindObjectsSortMode.None))
        {
            if (!lm.name.StartsWith("Landmark_NeutralTown")) continue;
            var houses = new List<Transform>();
            foreach (Transform ch in lm)
            {
                if (ch.name.StartsWith("ModelHD_Rumah")) houses.Add(ch);
                else if (ch.name.StartsWith("ModelHD_Gereja"))
                {
                    ch.localPosition = new Vector3(0f, 0f, 22f);
                    ch.localRotation = Quaternion.identity;
                    n++;
                }
            }
            for (int i = 0; i < houses.Count; i++)
            {
                float ang = i / Mathf.Max(houses.Count, 1) *
                            Mathf.PI * 2f + 0.35f;
                houses[i].localPosition = new Vector3(
                    Mathf.Cos(ang) * 27f, 0f, Mathf.Sin(ang) * 27f);
                houses[i].localRotation = Quaternion.Euler(0f,
                    -ang * Mathf.Rad2Deg + 90f, 0f);
                houses[i].localScale = Vector3.one;
                n++;
            }
            Debug.Log("HD_TOWN " + lm.name + " houses=" + houses.Count +
                      " world=" + lm.position);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("HD_TOWN_FIXED n=" + n);
    }
}
