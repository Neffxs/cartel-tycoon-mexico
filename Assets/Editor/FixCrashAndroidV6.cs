using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Fix crash Android v6: Main.unity adalah satu-satunya aset
/// biner di proyek Force Text (MainMenu YAML). Buka scene,
/// hitung + hapus missing-script, tandai dirty, SaveScene
/// agar ter-serialize ulang sebagai YAML teks. Log bukti
/// FIXV6_RESAVE. Jalankan batchmode:
/// -executeMethod FixCrashAndroidV6.ResaveMain
/// </summary>
public static class FixCrashAndroidV6
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    public static void ResaveMain()
    {
        string full = Path.Combine(
            Directory.GetCurrentDirectory(), ScenePath);
        long before = new FileInfo(full).Length;
        string headBefore = Head(full);

        Scene scene = EditorSceneManager.OpenScene(
            ScenePath, OpenSceneMode.Single);
        var roots = scene.GetRootGameObjects();
        int objects = 0, missingBefore = 0, removed = 0;
        foreach (var root in roots)
        {
            foreach (var t in root.GetComponentsInChildren<
                         Transform>(true))
            {
                objects++;
                int m = GameObjectUtility
                    .GetMonoBehavioursWithMissingScriptCount(
                        t.gameObject);
                if (m > 0)
                {
                    missingBefore += m;
                    Debug.Log("FIXV6 missingScript di '" +
                              t.gameObject.name + "' x" + m);
                    removed += GameObjectUtility
                        .RemoveMonoBehavioursWithMissingScript(
                            t.gameObject);
                }
            }
        }
        int markers = Object.FindObjectsByType<
            GameTycoon.Core.TerritoryMarker>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None).Length;
        int balance = Object.FindObjectsByType<
            GameTycoon.Core.GameBalanceManager>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None).Length;
        int surfaces = Object.FindObjectsByType<
            GameTycoon.UI.MinimapSurface>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None).Length;

        Debug.Log("FIXV6 serializationMode=" +
                  EditorSettings.serializationMode);
        EditorSettings.serializationMode =
            SerializationMode.ForceText;
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!Head(full).StartsWith("%YAML"))
        {
            // Scene biner lama lengket formatnya walau
            // ForceText: simpan sebagai file BARU (YAML),
            // lalu timpa Main.unity (meta/guid tetap).
            const string copyPath =
                "Assets/Scenes/Main_resaved.unity";
            bool copySaved = EditorSceneManager.SaveScene(
                scene, copyPath, true);
            string copyFull = Path.Combine(
                Directory.GetCurrentDirectory(), copyPath);
            Debug.Log("FIXV6 copySaved=" + copySaved +
                      " copyHead=" + Head(copyFull) +
                      " copyBytes=" +
                      new FileInfo(copyFull).Length);
            if (copySaved && Head(copyFull).StartsWith("%YAML"))
            {
                File.Copy(copyFull, full, true);
                File.Delete(copyFull);
                string copyMeta = copyFull + ".meta";
                if (File.Exists(copyMeta)) File.Delete(copyMeta);
                AssetDatabase.Refresh();
            }
        }
        long after = new FileInfo(full).Length;
        string headAfter = Head(full);
        Debug.Log("FIXV6_RESAVE saved=" + saved +
                  " roots=" + roots.Length +
                  " objects=" + objects +
                  " missingBefore=" + missingBefore +
                  " removed=" + removed +
                  " territoryMarkers=" + markers +
                  " balanceManagers=" + balance +
                  " minimapSurfaces=" + surfaces +
                  " bytesBefore=" + before +
                  " headBefore=" + headBefore +
                  " bytesAfter=" + after +
                  " headAfter=" + headAfter);
        if (!saved || !headAfter.StartsWith("%YAML"))
            EditorApplication.Exit(1);
    }

    public static void AuditEmbedded()
    {
        var scene = EditorSceneManager.OpenScene(
            ScenePath, OpenSceneMode.Single);
        var all = AssetDatabase.LoadAllAssetsAtPath(ScenePath);
        var counts = new System.Collections.Generic
            .Dictionary<string, int>();
        foreach (var o in all)
        {
            if (o == null) continue;
            string t = o.GetType().Name;
            counts[t] = counts.TryGetValue(t, out var c) ? c + 1 : 1;
            if (t == "AudioClip" || t == "NavMeshData" ||
                t == "Mesh" || t == "MonoScript")
                Debug.Log("FIXV6 embedded " + t + " '" + o.name + "'");
        }
        foreach (var kv in counts)
            Debug.Log("FIXV6 embeddedCount " + kv.Key + "=" + kv.Value);
        foreach (var src in Object.FindObjectsByType<AudioSource>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
            Debug.Log("FIXV6 audioSource '" + src.gameObject.name +
                      "' clip=" + (src.clip ? src.clip.name +
                      " path=" + AssetDatabase.GetAssetPath(src.clip)
                      : "null"));
        foreach (var surf in Object.FindObjectsByType<
                     Unity.AI.Navigation.NavMeshSurface>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
            Debug.Log("FIXV6 navSurface '" + surf.gameObject.name +
                      "' data=" + (surf.navMeshData ?
                      surf.navMeshData.name + " path=" +
                      AssetDatabase.GetAssetPath(surf.navMeshData)
                      : "null"));
    }

    public static void ExternalizeEmbedded()
    {
        var scene = EditorSceneManager.OpenScene(
            ScenePath, OpenSceneMode.Single);
        const string dir = "Assets/_Project/Data/NavMesh";
        if (!AssetDatabase.IsValidFolder(dir))
        {
            AssetDatabase.CreateFolder(
                "Assets/_Project/Data", "NavMesh");
        }
        int nav = 0, clips = 0;
        foreach (var surf in Object.FindObjectsByType<
                     Unity.AI.Navigation.NavMeshSurface>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (surf.navMeshData == null) continue;
            if (!string.IsNullOrEmpty(AssetDatabase
                    .GetAssetPath(surf.navMeshData))) continue;
            string path = dir + "/" + surf.navMeshData.name +
                          ".asset";
            var copy = Object.Instantiate(surf.navMeshData);
            copy.name = surf.navMeshData.name;
            AssetDatabase.CreateAsset(copy, path);
            surf.navMeshData = copy;
            EditorUtility.SetDirty(surf);
            nav++;
            Debug.Log("FIXV6 navMeshExternal " + path);
        }
        foreach (var src in Object.FindObjectsByType<AudioSource>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (src.clip == null) continue;
            if (!string.IsNullOrEmpty(
                    AssetDatabase.GetAssetPath(src.clip))) continue;
            Debug.Log("FIXV6 clearEmbeddedClip '" +
                      src.gameObject.name + "' clip=" +
                      src.clip.name);
            src.clip = null;
            EditorUtility.SetDirty(src);
            clips++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        string full = Path.Combine(
            Directory.GetCurrentDirectory(), ScenePath);
        Debug.Log("FIXV6_EXTERNALIZE saved=" + saved +
                  " nav=" + nav + " clipsCleared=" + clips +
                  " bytes=" + new FileInfo(full).Length +
                  " head=" + Head(full));
        AssetDatabase.SaveAssets();
    }

    public static void TestFormat()
    {
        Debug.Log("FIXV6 mode=" + EditorSettings.serializationMode);
        var empty = EditorSceneManager.NewScene(
            NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        EditorSceneManager.SaveScene(empty,
            "Assets/Scenes/TestEmpty.unity");
        var menu = EditorSceneManager.OpenScene(
            "Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
        EditorSceneManager.SaveScene(menu,
            "Assets/Scenes/TestMenuCopy.unity", true);
        foreach (var f in new[] { "TestEmpty", "TestMenuCopy" })
        {
            string fp = Path.Combine(Directory.GetCurrentDirectory(),
                "Assets/Scenes/" + f + ".unity");
            Debug.Log("FIXV6 test " + f + " head=" + Head(fp) +
                      " bytes=" + new FileInfo(fp).Length);
        }
    }

    static string Head(string path)
    {
        using (var fs = File.OpenRead(path))
        {
            var buf = new byte[5];
            int n = fs.Read(buf, 0, 5);
            return System.Text.Encoding.ASCII.GetString(buf, 0, n)
                .Replace("\0", "\\0");
        }
    }
}
