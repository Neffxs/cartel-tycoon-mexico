using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// FIX2: teks Heat di HUD atas tidak terpotong. RectTransform lebar
/// minimal 240 tinggi 36, overflow sebaris. HeatBarBg tidak diubah;
/// posisinya dilaporkan untuk cek tabrakan visual.
/// </summary>
public static class FixHeatLabel
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        GameObject heat = null, bar = null;
        foreach (var t in Object.FindObjectsByType<Transform>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name == "Heat") heat = t.gameObject;
            if (t.name == "HeatBarBg") bar = t.gameObject;
        }
        if (heat == null) { Debug.LogError("FIXHEAT Heat tidak ditemukan"); return; }

        var r = heat.GetComponent<RectTransform>();
        r.sizeDelta = new Vector2(Mathf.Max(240f, r.sizeDelta.x), 36f);

        string jenis = "tidak ada teks";
        var legacy = heat.GetComponent<Text>();
        var tmp = heat.GetComponent<TMP_Text>();
        if (legacy != null)
        {
            legacy.horizontalOverflow = HorizontalWrapMode.Overflow;
            legacy.verticalOverflow = VerticalWrapMode.Truncate;
            jenis = "UI.Text";
        }
        else if (tmp != null)
        {
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            jenis = "TMP_Text";
        }

        string barInfo = "HeatBarBg tidak ditemukan";
        if (bar != null)
        {
            var br = bar.GetComponent<RectTransform>();
            barInfo = "HeatBarBg pos=" + br.anchoredPosition +
                      " size=" + br.sizeDelta;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("FIXHEAT jenis=" + jenis + " heatPos=" + r.anchoredPosition +
                  " heatSize=" + r.sizeDelta + " " + barInfo + " saved=" + saved);
    }
}
