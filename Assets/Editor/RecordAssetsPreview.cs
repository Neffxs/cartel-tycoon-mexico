using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 4, satu rekaman 1280x720 30fps: aset ternormalisasi muncul
/// berjajar di grid 2x2 tanpa overlap, kamera pan/zoom, lalu tombol
/// FARM Tahap 3 ditekan (preview placement muncul) dan dibatalkan.
/// Batchmode: -executeMethod RecordAssetsPreview.Run
/// </summary>
public static class RecordAssetsPreview
{
    const int Width = 1280, Height = 720, Fps = 30;
    const float Duration = 16f;
    static readonly string FrameDir =
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile)
        + "/workspace/game-tycoon/frames/assets";

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var cam = Object.FindFirstObjectByType<Camera>();
        var iso = cam.GetComponent<MobileIsometricCamera>();
        var placement = Object.FindFirstObjectByType<BuildingPlacementSystem>();
        placement.Init();
        var economy = Object.FindFirstObjectByType<EconomyAndHeatManager>();
        economy.Init();
        var hud = Object.FindFirstObjectByType<TycoonHUDManager>();
        hud.Bind(economy);

        string[] names = { "cactus", "rock", "house", "warehouse", "greenhouse",
                           "pickup", "suv", "helicopter", "airplane", "palm" };
        var prefabs = new GameObject[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/_Project/ExternalAssets/Normalized/{names[i]}_Normalized.prefab");
            Debug.Log($"ASSET_PREFAB {names[i]} ok={prefabs[i] != null}");
        }

        var canvas = Object.FindFirstObjectByType<Canvas>();
        var labelGo = new GameObject("LabelFase", typeof(RectTransform), typeof(Text));
        labelGo.transform.SetParent(canvas.transform, false);
        var labelRect = labelGo.GetComponent<RectTransform>();
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 0f);
        labelRect.pivot = new Vector2(0f, 0f);
        labelRect.anchoredPosition = new Vector2(24f, 235f);
        labelRect.sizeDelta = new Vector2(1200f, 60f);
        var label = labelGo.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 32;
        label.fontStyle = FontStyle.Bold;
        label.color = Color.white;
        var shadow = labelGo.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);

        Directory.CreateDirectory(FrameDir);
        foreach (string f in Directory.GetFiles(FrameDir)) File.Delete(f);

        var rt = new RenderTexture(Width, Height, 24);
        cam.targetTexture = rt;
        cam.aspect = (float)Width / Height;
        iso.smoothing = 8f;
        iso.SetDesired(new Vector3(0f, 0f, 0f), 45f, 30f);
        iso.SnapToDesired();

        var spawned = new GameObject[names.Length];
        bool farmPressed = false, farmCancelled = false;
        int frames = Mathf.RoundToInt(Duration * Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)Fps;
            float dt = 1f / Fps;

            // Aset muncul satu per 0.7 dtk, 2 baris x 5, grid 2x2 (jarak 4).
            for (int a = 0; a < names.Length; a++)
            {
                if (spawned[a] == null && prefabs[a] != null && t >= 0.3f + a * 0.7f)
                {
                    float x = -8f + (a % 5) * 4f;
                    float z = a < 5 ? 4f : -2f;
                    spawned[a] = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[a]);
                    spawned[a].transform.position = new Vector3(x, 0f, z);
                    var col = spawned[a].GetComponent<BoxCollider>();
                    Debug.Log($"ASSET_SPAWN {names[a]} pos=({x},{z}) collider={col.size}");
                }
            }

            // Kamera: diam -> pan kanan -> zoom dekat -> kembali.
            Vector3 target = t < 8f ? Vector3.zero :
                t < 11f ? new Vector3(4f, 0f, 1f) : Vector3.zero;
            float zoom = t < 8f ? 30f : t < 11f ? 18f : 30f;
            iso.SetDesired(target, 45f, zoom);
            iso.StepSmoothing(dt);

            // Tombol Tahap 3 masih jalan: tekan FARM lalu BATAL.
            if (!farmPressed && t >= 12.5f)
            {
                placement.SelectBuilding(0);
                farmPressed = true;
                Debug.Log("ASSET_TOMBOL_FARM preview=" + placement.IsPlacing);
            }
            if (farmPressed && !farmCancelled && t >= 14.5f)
            {
                placement.CancelPlacement();
                farmCancelled = true;
                Debug.Log("ASSET_TOMBOL_BATAL placing=" + placement.IsPlacing);
            }

            placement.RefreshFloatingButtons();
            hud.Refresh();
            label.text =
                t < 8f ? "Aset HD ternormalisasi: pivot Y=0, footprint 1.8x1.8, grid 2x2" :
                t < 12.5f ? "Kamera pan + zoom, aset tidak overlap" :
                t < 14.5f ? "Tombol FARM Tahap 3 masih jalan" :
                "BATAL ditekan, semua tombol utuh";

            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(FrameDir, $"frame_{i:D4}.png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            RenderTexture.active = null;
        }
        cam.targetTexture = null;
        Debug.Log("RECORD_OK frames=" + frames + " dir=" + FrameDir);
    }
}
