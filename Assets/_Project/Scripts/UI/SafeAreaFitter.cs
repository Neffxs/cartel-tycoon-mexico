using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameTycoon.UI
{
    /// <summary>
    /// SafeArea untuk root Canvas HUD (notch / punch-hole, target
    /// Samsung Galaxy S10 Lite). Terpasang otomatis di setiap root
    /// Canvas ScreenSpaceOverlay/Camera saat scene dimuat: semua anak
    /// langsung Canvas dipindah ke panel "SafeArea" yang anchor-nya
    /// mengikuti Screen.safeArea, termasuk UI yang dibuat dinamis
    /// belakangan (dicek berkala). Di Editor/desktop safeArea = layar
    /// penuh sehingga tampilan tidak berubah.
    /// </summary>
    [DisallowMultipleComponent]
    public class SafeAreaFitter : MonoBehaviour
    {
        RectTransform _panel;
        Rect _lastSafeArea;
        Vector2Int _lastScreen;
        float _nextAdoptCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            InstallAll();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => InstallAll();

        static void InstallAll()
        {
            foreach (var canvas in FindObjectsByType<Canvas>(
                         FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas) continue;
                if (canvas.renderMode == RenderMode.WorldSpace) continue;
                if (canvas.GetComponent<SafeAreaFitter>() == null)
                    canvas.gameObject.AddComponent<SafeAreaFitter>();
            }
        }

        void Awake()
        {
            var go = new GameObject("SafeArea", typeof(RectTransform));
            _panel = (RectTransform)go.transform;
            _panel.SetParent(transform, false);
            _panel.anchorMin = Vector2.zero;
            _panel.anchorMax = Vector2.one;
            _panel.offsetMin = Vector2.zero;
            _panel.offsetMax = Vector2.zero;
            _panel.SetAsFirstSibling();
            AdoptChildren();
            Apply(force: true);
        }

        /// <summary>Pindah anak langsung Canvas (selain panel) ke SafeArea.</summary>
        void AdoptChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child == _panel) continue;
                if (child is RectTransform)
                    child.SetParent(_panel, false);
            }
        }

        void Update()
        {
            // UI dinamis tahap-tahap dibuat sebagai anak Canvas setelah
            // scene jalan; adopsi berkala agar ikut aman dari notch.
            if (Time.unscaledTime >= _nextAdoptCheck)
            {
                _nextAdoptCheck = Time.unscaledTime + 0.5f;
                if (transform.childCount > 1) AdoptChildren();
            }
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (Screen.safeArea != _lastSafeArea || screen != _lastScreen)
                Apply(force: false);
        }

        void Apply(bool force)
        {
            if (_panel == null || Screen.width <= 0 || Screen.height <= 0)
                return;
            Rect safe = Screen.safeArea;
            _lastSafeArea = safe;
            _lastScreen = new Vector2Int(Screen.width, Screen.height);
            _panel.anchorMin = new Vector2(
                safe.xMin / Screen.width, safe.yMin / Screen.height);
            _panel.anchorMax = new Vector2(
                safe.xMax / Screen.width, safe.yMax / Screen.height);
            _panel.offsetMin = Vector2.zero;
            _panel.offsetMax = Vector2.zero;
            if (force)
                Debug.Log("[SafeArea] terpasang di Canvas '" + name +
                          "' safeArea=" + safe + " screen=" +
                          Screen.width + "x" + Screen.height);
        }
    }
}
