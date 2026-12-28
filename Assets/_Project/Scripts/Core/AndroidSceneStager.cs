using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GameTycoon.Core
{
    /// <summary>
    /// Fix crash Android v3: scene Main sangat besar (6.246
    /// transform, 1.838 renderer aktif, Canvas 1.451 anak,
    /// Environment 2.571 anak, Territories 1.261 anak, 103
    /// komponen custom aktif). Di S10 Lite proses mati ~1 detik
    /// setelah tap Career (overlay MEMUAT tampil), jadi beban
    /// aktivasi + render frame pertama disebar:
    /// - root visual berat dimatikan sebelum frame pertama Main
    ///   digambar, lalu diaktifkan satu per dua frame;
    /// - post-processing + SMAA kamera dimatikan di Android
    ///   (VolumeProfile proyek komponennya null semua, dan
    ///   bloom/SMAA adalah permukaan crash driver Adreno lama);
    /// - tiap langkah dicatat CrashLogger.
    /// Manager gameplay TIDAK dimatikan (urutan Awake/Start dan
    /// referensi antar-manager tetap persis seperti editor).
    /// Di editor/desktop tidak melakukan apa-apa.
    /// </summary>
    public class AndroidSceneStager : MonoBehaviour
    {
        static readonly string[] HeavyRoots =
        {
            "LogistikKurir",
            "MarkasRival_Los Halcones",
            "MarkasRival_Cartel Escorpion",
            "MarkasRival_La Hermandad Roja",
            "Tahap28RegionalMayorSystem",
            "Tahap29TownProsperityManager",
            "Tahap30BankLoanLuxurySystem",
            "Tahap20TerrorContract",
            "TerritoriesTahap10",
            "Environment_Peta1200",
        };

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Application.platform != RuntimePlatform.Android)
                return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(),
                          LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Main") return;
            if (FindFirstObjectByType<AndroidSceneStager>() != null)
                return;
            var go = new GameObject("AndroidSceneStagerV3");
            go.AddComponent<AndroidSceneStager>();
        }

        void Awake()
        {
            // Matikan post + SMAA sebelum frame pertama Main.
            var cam = UnityEngine.Camera.main;
            if (cam != null)
            {
                cam.allowHDR = false;
                cam.allowMSAA = false;
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.renderPostProcessing = false;
                    data.antialiasing = AntialiasingMode.None;
                }
            }
            foreach (var volume in FindObjectsByType<Volume>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
                volume.enabled = false;
            CrashLogger.Mark("STAGER post/SMAA/volume mati");

            var staged = new List<GameObject>();
            foreach (string rootName in HeavyRoots)
            {
                var root = GameObject.Find(rootName);
                if (root != null && root.activeSelf)
                {
                    root.SetActive(false);
                    staged.Add(root);
                }
            }
            CrashLogger.Mark("STAGER root berat ditahan=" +
                             staged.Count);
            // Renderer prop jauh dimatikan SEBELUM root visual
            // diaktifkan, jadi aktivasi tidak menggambar semua.
            var culling0 = FindFirstObjectByType<PropCullingManager>();
            if (culling0 != null) culling0.Refresh();
            StartCoroutine(ActivateStaged(staged));
        }

        IEnumerator ActivateStaged(List<GameObject> staged)
        {
            // Beri HUD + tanah 3 frame tampil duluan.
            for (int i = 0; i < 3; i++)
                yield return new WaitForEndOfFrame();
            foreach (var root in staged)
            {
                if (root == null) continue;
                CrashLogger.Mark("STAGER aktifkan " + root.name);
                root.SetActive(true);
                var culling = FindFirstObjectByType<PropCullingManager>();
                if (culling != null) culling.Refresh();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
            }
            CrashLogger.Mark("STAGER_SELESAI semua root aktif");
            // Culling prop langsung dievaluasi setelah semua aktif.
            var cullingAkhir = FindFirstObjectByType<PropCullingManager>();
            if (cullingAkhir != null) cullingAkhir.Refresh();
            Destroy(gameObject);
        }
    }
}
