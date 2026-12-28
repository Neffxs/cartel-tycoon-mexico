using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameTycoon.Core
{
    /// <summary>
    /// Fix crash Android v3: logger langkah terakhir ke file.
    /// Ditulis ke persistentDataPath DAN folder eksternal aplikasi
    /// (Android/data/com.dixky.carteltycoonmexico/files/
    /// cartel-crash-log.txt) agar bisa dibuka Dixky dari file
    /// manager tanpa izin khusus. Setiap Mark langsung di-append
    /// + flush, jadi bila proses mati native/OOM, baris terakhir
    /// menunjukkan titik crash-nya.
    /// </summary>
    public class CrashLogger : MonoBehaviour
    {
        static readonly object Lock = new object();
        static string _internalPath;
        static string _externalPath;
        static bool _booted;

        public static string ExternalLogPath => _externalPath;

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (_booted) return;
            _booted = true;
            try
            {
                _internalPath = Path.Combine(
                    Application.persistentDataPath,
                    "cartel-crash-log.txt");
                _externalPath = ResolveExternalPath();
                // Sesi baru: mulai file bersih agar mudah dibaca.
                // Header dinamis dari versi aplikasi agar tidak
                // lagi tertinggal "v3" di build berikutnya.
                WriteAll("=== Cartel Tycoon crash log version=" +
                         Application.version +
                         " buildGUID=" + Application.buildGUID +
                         " ===\n");
                Mark("BOOT device=" + SystemInfo.deviceModel +
                     " gpu=" + SystemInfo.graphicsDeviceName +
                     " api=" + SystemInfo.graphicsDeviceType +
                     " ramMB=" + SystemInfo.systemMemorySize +
                     " vramMB=" + SystemInfo.graphicsMemorySize +
                     " android=" + SystemInfo.operatingSystem);
                Application.logMessageReceivedThreaded += OnLog;
                Application.lowMemory += OnLowMemory;
                SceneManager.sceneLoaded += OnSceneLoaded;
                var go = new GameObject("CrashLoggerV3");
                DontDestroyOnLoad(go);
                go.AddComponent<CrashLogger>();
            }
            catch { /* logger tidak boleh menjatuhkan game */ }
        }

        static string ResolveExternalPath()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass(
                           "com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>(
                           "currentActivity"))
                using (var dir = activity.Call<AndroidJavaObject>(
                           "getExternalFilesDir", (string)null))
                {
                    if (dir != null)
                        return Path.Combine(
                            dir.Call<string>("getAbsolutePath"),
                            "cartel-crash-log.txt");
                }
            }
            catch { }
#endif
            return _internalPath;
        }

        static void WriteAll(string text)
        {
            lock (Lock)
            {
                try { File.WriteAllText(_internalPath, text); }
                catch { }
                try
                {
                    if (_externalPath != null &&
                        _externalPath != _internalPath)
                        File.WriteAllText(_externalPath, text);
                }
                catch { }
            }
        }

        /// <summary>Catat satu langkah, langsung flush ke file.</summary>
        public static void Mark(string step)
        {
            try
            {
                string line = DateTime.Now.ToString("HH:mm:ss.fff") +
                    " t=" + Time.realtimeSinceStartup.ToString("F2") +
                    " frame=" + Time.frameCount + " " + step + "\n";
                lock (Lock)
                {
                    try { File.AppendAllText(_internalPath, line); }
                    catch { }
                    try
                    {
                        if (_externalPath != null &&
                            _externalPath != _internalPath)
                            File.AppendAllText(_externalPath, line);
                    }
                    catch { }
                }
            }
            catch { }
        }

        static void OnLog(string condition, string stackTrace,
                          LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception ||
                type == LogType.Assert)
                Mark("LOG_" + type + " " + condition + " | " +
                     (stackTrace ?? "").Replace("\n", " / "));
        }

        static void OnLowMemory()
        {
            Mark("LOW_MEMORY memori rendah, unload aset tak terpakai");
            Resources.UnloadUnusedAssets();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Mark("SCENE_LOADED " + scene.name);
            var logger = FindFirstObjectByType<CrashLogger>();
            if (logger != null && scene.name == "Main")
                logger.StartCoroutine(logger.MainHeartbeat());
        }

        IEnumerator MainHeartbeat()
        {
            int[] marks = { 1, 2, 3, 5, 10, 30, 60, 180, 600 };
            int frame = 0, next = 0;
            while (next < marks.Length)
            {
                yield return new WaitForEndOfFrame();
                frame++;
                if (frame >= marks[next])
                {
                    Mark("MAIN_FRAME_" + marks[next] +
                         (marks[next] >= 600 ? " STABIL" : ""));
                    next++;
                }
            }
        }
    }
}
