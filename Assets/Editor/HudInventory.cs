using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class HudInventory
{
    public static void Run()
    {
        var sb = new StringBuilder();
        foreach (var scenePath in new[] {
            "Assets/Scenes/MainMenu.unity", "Assets/Scenes/Main.unity" })
        {
            EditorSceneManager.OpenScene(scenePath);
            sb.AppendLine("=== " + scenePath);
            foreach (var canvas in Object.FindObjectsByType<Canvas>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var scaler = canvas.GetComponent<CanvasScaler>();
                sb.AppendLine($"CANVAS {canvas.name} active={canvas.gameObject.activeInHierarchy} mode={canvas.renderMode} sort={canvas.sortingOrder} scaler={(scaler ? scaler.uiScaleMode + " ref=" + scaler.referenceResolution + " match=" + scaler.matchWidthOrHeight : "none")} raycaster={canvas.GetComponent<GraphicRaycaster>() != null} children={canvas.transform.childCount}");
                for (int i = 0; i < canvas.transform.childCount; i++)
                {
                    var child = canvas.transform.GetChild(i);
                    var rt = child.GetComponent<RectTransform>();
                    var img = child.GetComponent<Image>();
                    var btn = child.GetComponent<Button>();
                    var txt = child.GetComponentInChildren<Text>(true);
                    string label = txt != null ? txt.text.Replace("\n", " / ") : "";
                    if (label.Length > 60) label = label.Substring(0, 60);
                    sb.AppendLine($"  [{i}] {child.name} active={child.gameObject.activeSelf} btn={btn != null} img={(img ? img.color.ToString() + " ray=" + img.raycastTarget : "-")} anchor={rt.anchorMin}-{rt.anchorMax} pos={rt.anchoredPosition} size={rt.sizeDelta} kids={child.childCount} label='{label}'");
                }
            }
            foreach (var es in Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                sb.AppendLine($"EVENTSYSTEM {es.name} active={es.gameObject.activeInHierarchy}");
                foreach (var c in es.GetComponents<Component>())
                    sb.AppendLine("   comp " + c.GetType().FullName);
            }
        }
        string path = System.Environment.GetFolderPath(
            System.Environment.SpecialFolder.UserProfile) +
            "/workspace/game-tycoon/hud-inventory.txt";
        File.WriteAllText(path, sb.ToString());
        Debug.Log("HUD_INVENTORY_DONE " + path);
    }
}
