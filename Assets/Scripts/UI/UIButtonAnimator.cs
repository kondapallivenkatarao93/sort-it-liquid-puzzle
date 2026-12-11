using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SortIt.UI
{
    /// <summary>
    /// Reusable DOTween button juice component providing tactile press shrink,
    /// spring release bounce, and optional subtle CTA breathing animation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIButtonAnimator : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private float pressedScale = 0.92f;
        [SerializeField] private float pressDuration = 0.08f;
        [SerializeField] private float releaseDuration = 0.16f;
        [SerializeField] private bool idlePulse;
        [SerializeField] private float idlePulseScale = 1.035f;
        [SerializeField] private float idlePulseDuration = 1.25f;

        private Selectable _selectable;
        private Vector3 _baseScale = Vector3.one;
        private bool _baseScaleCaptured;
        private Tween _scaleTween;
        private Tween _idleTween;

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
            CaptureBaseScale();
        }

        private void OnEnable()
        {
            CaptureBaseScale();
            transform.localScale = _baseScale;
            if (idlePulse && Application.isPlaying)
                StartIdlePulse();
        }

        private void OnDisable()
        {
            KillTweens();
            if (_baseScaleCaptured)
                transform.localScale = _baseScale;
        }

        private void OnDestroy()
        {
            KillTweens();
        }

        public void Configure(bool enableIdlePulse)
        {
            idlePulse = enableIdlePulse;
            if (enabled && gameObject.activeInHierarchy && Application.isPlaying)
            {
                if (idlePulse)
                    StartIdlePulse();
                else
                    StopIdlePulse();
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_selectable != null && !_selectable.IsInteractable())
                return;

            StopIdlePulse();
            _scaleTween?.Kill();
            _scaleTween = transform.DOScale(_baseScale * pressedScale, pressDuration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            RestoreBounce();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            RestoreBounce();
        }

        private void RestoreBounce()
        {
            _scaleTween?.Kill();
            _scaleTween = transform.DOScale(_baseScale, releaseDuration)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    if (idlePulse && enabled && gameObject.activeInHierarchy && Application.isPlaying)
                        StartIdlePulse();
                });
        }

        private void StartIdlePulse()
        {
            if (_idleTween != null && _idleTween.IsActive())
                return;

            _idleTween = transform.DOScale(_baseScale * idlePulseScale, idlePulseDuration)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        private void StopIdlePulse()
        {
            _idleTween?.Kill();
            _idleTween = null;
        }

        private void CaptureBaseScale()
        {
            if (!_baseScaleCaptured)
            {
                Vector3 ls = transform.localScale;
                _baseScale = ls.sqrMagnitude > 0.0001f ? ls : Vector3.one;
                _baseScaleCaptured = true;
            }
        }

        private void KillTweens()
        {
            _scaleTween?.Kill();
            _scaleTween = null;
            _idleTween?.Kill();
            _idleTween = null;
        }
    }
}
