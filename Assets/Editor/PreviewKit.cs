using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Unity.AI.Navigation;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>Util bersama perekam preview: buka scene, label fase, tangkap frame.</summary>
public static class PreviewKit
{
    public const int Width = 1280, Height = 720, Fps = 30;

    public class Rig
    {
        public Camera Cam;
        public MobileIsometricCamera Iso;
        public BuildingPlacementSystem Placement;
        public EconomyAndHeatManager Economy;
        public TycoonHUDManager Hud;
        public Text Label;
        public Text Stats;
        public RenderTexture Rt;
        public string FrameDir;
    }

    public static Rig Open(string frameSubdir)
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var rig = new Rig();
        rig.Cam = Object.FindFirstObjectByType<Camera>();
        rig.Iso = rig.Cam.GetComponent<MobileIsometricCamera>();
        rig.Placement = Object.FindFirstObjectByType<BuildingPlacementSystem>();
        rig.Placement.Init();
        rig.Economy = Object.FindFirstObjectByType<EconomyAndHeatManager>();
        rig.Economy.Init();
        rig.Hud = Object.FindFirstObjectByType<TycoonHUDManager>();
        rig.Hud.Bind(rig.Economy);

        // NavMesh hasil bake dipakai SamplePosition perencana jalur kurir.
        // Peta 1200: satu surface per region, semuanya didaftarkan.
        foreach (NavMeshSurface surface in
                 Object.FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None))
            if (surface.navMeshData != null)
                UnityEngine.AI.NavMesh.AddNavMeshData(surface.navMeshData);

        var canvas = Object.FindFirstObjectByType<Canvas>();
        rig.Label = MakeLabel(canvas.transform, 235f, 32);
        rig.Stats = MakeLabel(canvas.transform, 185f, 27);

        rig.FrameDir = System.Environment.GetFolderPath(
                           System.Environment.SpecialFolder.UserProfile)
                       + "/workspace/game-tycoon/frames/" + frameSubdir;
        Directory.CreateDirectory(rig.FrameDir);
        foreach (string f in Directory.GetFiles(rig.FrameDir)) File.Delete(f);

        rig.Rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        rig.Cam.targetTexture = rig.Rt;
        rig.Cam.aspect = (float)Width / Height;
        rig.Iso.smoothing = 3.6f;
        return rig;
    }

    static Text MakeLabel(Transform canvas, float y, int fontSize)
    {
        var go = new GameObject("LabelPreview", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(canvas, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(24f, y);
        rect.sizeDelta = new Vector2(1230f, 56f);
        var text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.color = Color.white;
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    /// <summary>Interpolasi keyframe kamera (target, yaw, zoom) smoothstep.</summary>
    public static void CameraAt(Rig rig, float t, float[] kt, Vector3[] targets,
                                float[] yaws, float[] zooms, float dt)
    {
        int seg = 0;
        while (seg < kt.Length - 2 && t > kt[seg + 1]) seg++;
        float f = Mathf.Clamp01((t - kt[seg]) / (kt[seg + 1] - kt[seg]));
        f = f * f * (3f - 2f * f);
        rig.Iso.SetDesired(Vector3.Lerp(targets[seg], targets[seg + 1], f),
                           Mathf.LerpAngle(yaws[seg], yaws[seg + 1], f),
                           Mathf.Lerp(zooms[seg], zooms[seg + 1], f));
        rig.Iso.StepSmoothing(dt);
    }

    public static void TickWorld(Rig rig, float dt)
    {
        foreach (BuildingBase bb in rig.Economy.Buildings) bb.TickBuilding(dt);
        rig.Economy.Tick(dt);
        rig.Placement.RefreshFloatingButtons();
        rig.Hud.Refresh();
    }

    public static void Capture(Rig rig, int frame)
    {
        Canvas.ForceUpdateCanvases();
        rig.Cam.Render();
        RenderTexture.active = rig.Rt;
        var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(rig.FrameDir, $"frame_{frame:D4}.png"),
                           tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
    }

    public static void Close(Rig rig) => rig.Cam.targetTexture = null;
}
