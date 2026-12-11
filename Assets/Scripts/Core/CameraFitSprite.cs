using UnityEngine;

namespace SortIt.Core
{
    /// <summary>
    /// Automatically scales a SpriteRenderer backdrop to cover the orthographic camera viewport cleanly
    /// across Portrait mobile and wide WebGL browser windows without distortion.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class CameraFitSprite : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;

        private SpriteRenderer _sr;
        private float _lastAspect = -1f;
        private float _lastOrtho = -1f;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            if (targetCamera == null)
                targetCamera = Camera.main;
            Fit();
        }

        private void LateUpdate()
        {
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null || !cam.orthographic)
                return;

            if (!Mathf.Approximately(cam.aspect, _lastAspect) || !Mathf.Approximately(cam.orthographicSize, _lastOrtho))
                Fit();
        }

        public void Fit()
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (targetCamera == null) targetCamera = Camera.main;
            if (_sr == null || _sr.sprite == null || targetCamera == null || !targetCamera.orthographic)
                return;

            _lastAspect = targetCamera.aspect;
            _lastOrtho = targetCamera.orthographicSize;

            float worldH = targetCamera.orthographicSize * 2f;
            float worldW = worldH * targetCamera.aspect;

            Vector2 spriteSize = _sr.sprite.bounds.size;
            if (spriteSize.x <= 0.001f || spriteSize.y <= 0.001f)
                return;

            float coverScale = Mathf.Max(worldW / spriteSize.x, worldH / spriteSize.y) * 1.02f;
            transform.localScale = new Vector3(coverScale, coverScale, 1f);
            transform.position = new Vector3(targetCamera.transform.position.x, targetCamera.transform.position.y, transform.position.z);
        }
    }
}
