using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SortIt.Animation
{
    /// <summary>
    /// Handles unified touch and mouse tube selection using Unity's New Input System,
    /// cleanly ignoring clicks blocked by interactive uGUI overlays.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TubeSelectionController : MonoBehaviour
    {
        [SerializeField] private Camera gameplayCamera;
        [SerializeField] private LayerMask tubeLayerMask = ~0;

        private readonly List<RaycastResult> _uiRaycastResults = new List<RaycastResult>(16);
        private PointerEventData _pointerEventData;
        private EventSystem _cachedEventSystem;
        private bool _inputLocked;

        public event Action<int> OnTubeTapped;

        public bool IsInputLocked => _inputLocked;

        private void Awake()
        {
            if (gameplayCamera == null)
                gameplayCamera = Camera.main;
        }

        public void SetCamera(Camera cam)
        {
            gameplayCamera = cam;
        }

        public void SetInputLocked(bool locked)
        {
            _inputLocked = locked;
        }

        private void Update()
        {
            if (_inputLocked)
                return;

            Pointer pointer = Pointer.current;
            if (pointer == null)
                return;

            ButtonControl press = pointer.press;
            if (press == null || !press.wasPressedThisFrame)
                return;

            Vector2 screenPos = pointer.position.ReadValue();
            int pointerId = pointer is Touchscreen ts ? ts.primaryTouch.touchId.ReadValue() : -1;
            TrySelectAtScreenPosition(screenPos, pointerId);
        }

        /// <summary>
        /// Performs hit testing at the given screen position and invokes OnTubeTapped if a tube is hit.
        /// Can also be driven directly from automated PlayMode tests.
        /// </summary>
        public bool TrySelectAtScreenPosition(Vector2 screenPosition, int pointerId = -1)
        {
            if (_inputLocked)
                return false;

            if (IsScreenPointOverUI(screenPosition, pointerId))
                return false;

            Camera cam = gameplayCamera != null ? gameplayCamera : Camera.main;
            if (cam == null)
                return false;

            float depth = Mathf.Abs(cam.transform.position.z);
            Vector3 worldPoint = cam.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, depth));
            Collider2D hit = Physics2D.OverlapPoint(worldPoint, tubeLayerMask);
            if (hit == null)
                return false;

            TubeController tube = hit.GetComponent<TubeController>() ?? hit.GetComponentInParent<TubeController>();
            if (tube == null || !tube.IsInteractable || tube.IsPouring)
                return false;

            OnTubeTapped?.Invoke(tube.TubeIndex);
            return true;
        }

        public void SimulateTubeTap(int tubeIndex)
        {
            if (!_inputLocked)
                OnTubeTapped?.Invoke(tubeIndex);
        }

        private bool IsScreenPointOverUI(Vector2 screenPosition, int pointerId)
        {
            EventSystem current = EventSystem.current;
            if (current == null)
                return false;

            if (current.IsPointerOverGameObject(pointerId) || current.IsPointerOverGameObject(-1))
                return true;

            if (_cachedEventSystem != current || _pointerEventData == null)
            {
                _cachedEventSystem = current;
                _pointerEventData = new PointerEventData(current);
            }

            _pointerEventData.Reset();
            _pointerEventData.position = screenPosition;
            _uiRaycastResults.Clear();
            current.RaycastAll(_pointerEventData, _uiRaycastResults);
            return _uiRaycastResults.Count > 0;
        }
    }
}
