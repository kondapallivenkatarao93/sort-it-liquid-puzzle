using UnityEngine;

namespace SortIt.UI
{
    /// <summary>
    /// Clamps a panel RectTransform to Screen.safeArea for notched phones, tablets, and WebGL viewports.
    /// Zero per-frame allocations.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rectTransform;
        private Rect _lastSafeArea = Rect.zero;
        private Vector2Int _lastScreenSize = Vector2Int.zero;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            ApplySafeArea();
        }

        private void OnEnable()
        {
            ApplySafeArea();
        }

        private void Update()
        {
            if (Screen.safeArea != _lastSafeArea ||
                Screen.width != _lastScreenSize.x ||
                Screen.height != _lastScreenSize.y)
            {
                ApplySafeArea();
            }
        }

        public void ApplySafeArea()
        {
            if (_rectTransform == null)
                _rectTransform = GetComponent<RectTransform>();

            int screenW = Screen.width;
            int screenH = Screen.height;
            if (screenW <= 0 || screenH <= 0)
                return;

            Rect safe = Screen.safeArea;
            _lastSafeArea = safe;
            _lastScreenSize = new Vector2Int(screenW, screenH);

            Vector2 anchorMin = new Vector2(
                Mathf.Clamp01(safe.position.x / screenW),
                Mathf.Clamp01(safe.position.y / screenH));
            Vector2 anchorMax = new Vector2(
                Mathf.Clamp01((safe.position.x + safe.size.x) / screenW),
                Mathf.Clamp01((safe.position.y + safe.size.y) / screenH));

            _rectTransform.anchorMin = anchorMin;
            _rectTransform.anchorMax = anchorMax;
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }
    }
}
