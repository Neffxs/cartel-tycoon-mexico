using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameTycoon.Core
{
    /// <summary>
    /// Overlay model HD runtime untuk objek spawn primitif:
    /// SUV rival, markas rival, mobil patroli, drone kargo,
    /// kapal selam, aset mewah. Sembunyikan renderer primitif,
    /// pasang prefab Resources/HD (visual-only, tanpa collider).
    /// Idempoten berpenanda anak "ModelHD_Runtime".
    /// </summary>
    public class HDOverlay : MonoBehaviour
    {
        float _timer;

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded += (s, m) => TryCreate(s);
            TryCreate(SceneManager.GetActiveScene());
        }

        static void TryCreate(Scene scene)
        {
            if (scene.name != "Main") return;
            if (FindFirstObjectByType<HDOverlay>() != null) return;
            new GameObject("HDOverlayBootstrap").AddComponent<HDOverlay>();
        }

        void Start() => Scan();
        void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer <= 0f) { _timer = 1.5f; Scan(); }
        }

        void Scan()
        {
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
            {
                if (t == null || t.parent != null) continue;
                string n = t.name;
                string res = null;
                if (n == "SuvRival") res = "HD/suv_luxury";
                // Master2: markas rival = kompleks MasterOverhaulVisual, bukan HD/hacienda.
                else if (n.StartsWith("MobilPatroli")) res = "HD/police_car";
                else if (n == "DroneKargoTahap54") res = "HD/drone";
                else if (n == "KapalSelamTahap54") res = "HD/submarine";
                else if (n.StartsWith("AsetMewah_")) res = "HD/hotel";
                // Master2: HD/villa tidak dipakai lagi.
                if (res == null) continue;
                if (t.Find("ModelHD_Runtime") != null) continue;
                var prefab = Resources.Load<GameObject>(res);
                if (prefab == null) continue; // model belum ada: primitif tetap
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    if (!r.gameObject.name.StartsWith("Teks_") &&
                        !r.gameObject.name.StartsWith("Label"))
                        r.enabled = false;
                var go = Instantiate(prefab, t, false);
                go.name = "ModelHD_Runtime";
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                foreach (var c in go.GetComponentsInChildren<Collider>(true))
                    Destroy(c);
                Debug.Log("HD_OVERLAY " + n + " <- " + res);
            }
        }
    }
}
