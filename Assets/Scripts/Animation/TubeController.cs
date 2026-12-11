using DG.Tweening;
using SortIt.Data;
using UnityEngine;

namespace SortIt.Animation
{
    /// <summary>
    /// Controls a single glass tube instance: rest placement, selection lift, invalid shake, and liquid binding.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class TubeController : MonoBehaviour
    {
        public const string DefaultSortingLayer = "TubeGlass";
        public const string PouringSortingLayer = "PourStream";

        [Header("Components")]
        [SerializeField] private TubeView view;
        [SerializeField] private LiquidController liquidController;
        [SerializeField] private BoxCollider2D hitCollider;

        [Header("Interaction Feel")]
        [SerializeField] private float selectionLiftY = 0.42f;
        [SerializeField] private float selectionScaleMultiplier = 1.045f;
        [SerializeField] private float selectionDuration = 0.17f;

        private int _tubeIndex;
        private int _baseSortingOrder;
        private Vector3 _restPosition;
        private float _restScale = 1f;
        private bool _isSelected;
        private bool _isPouring;
        private bool _isInteractable = true;

        private Tween _moveTween;
        private Tween _scaleTween;
        private Tween _rotateTween;
        private Tween _shakeTween;

        public int TubeIndex => _tubeIndex;
        public Vector3 RestPosition => _restPosition;
        public float RestScale => _restScale;
        public bool IsSelected => _isSelected;
        public bool IsPouring => _isPouring;
        public bool IsInteractable
        {
            get => _isInteractable;
            set
            {
                _isInteractable = value;
                if (hitCollider != null)
                    hitCollider.enabled = value;
            }
        }

        public TubeView View => view;
        public LiquidController Liquid => liquidController;

        private void Awake()
        {
            if (view == null)
                view = GetComponent<TubeView>();
            if (liquidController == null)
                liquidController = GetComponentInChildren<LiquidController>();
            if (hitCollider == null)
                hitCollider = GetComponent<BoxCollider2D>();
        }

        private void OnDestroy()
        {
            KillActiveTweens(false);
        }

        public void Initialize(int tubeIndex, int baseSortingOrder)
        {
            _tubeIndex = tubeIndex;
            _baseSortingOrder = baseSortingOrder;
            ApplyRestingSorting();
            SetSelected(false, immediate: true);
        }

        public void BindTubeData(TubeData data, LiquidPaletteConfig palette, bool immediate = true)
        {
            if (liquidController == null)
                liquidController = GetComponentInChildren<LiquidController>();

            if (liquidController != null)
            {
                liquidController.SetFromTubeData(data, palette, immediate ? 0f : liquidController.CurrentTiltAngle);
            }

            bool completed = data != null && data.IsFull && data.IsAllSameColor();
            if (view != null)
                view.SetCompletedTint(completed);
        }

        public void SetRestTransform(Vector3 worldPos, float uniformScale, bool immediate = true)
        {
            _restPosition = worldPos;
            _restScale = Mathf.Max(0.2f, uniformScale);

            if (immediate || !Application.isPlaying)
            {
                KillActiveTweens(false);
                transform.position = _restPosition + (_isSelected ? new Vector3(0f, selectionLiftY * _restScale, 0f) : Vector3.zero);
                transform.localScale = Vector3.one * (_restScale * (_isSelected ? selectionScaleMultiplier : 1f));
                transform.localRotation = Quaternion.identity;
            }
            else
            {
                _moveTween?.Kill();
                _scaleTween?.Kill();
                Vector3 targetPos = _restPosition + (_isSelected ? new Vector3(0f, selectionLiftY * _restScale, 0f) : Vector3.zero);
                _moveTween = transform.DOMove(targetPos, 0.24f).SetEase(Ease.OutCubic);
                _scaleTween = transform.DOScale(Vector3.one * (_restScale * (_isSelected ? selectionScaleMultiplier : 1f)), 0.24f).SetEase(Ease.OutCubic);
            }
        }

        public void SetSelected(bool selected, bool immediate = false)
        {
            _isSelected = selected;
            if (view != null)
                view.SetSelectionGlow(selected, immediate);

            Vector3 targetPos = _restPosition + (selected ? new Vector3(0f, selectionLiftY * _restScale, 0f) : Vector3.zero);
            Vector3 targetScale = Vector3.one * (_restScale * (selected ? selectionScaleMultiplier : 1f));

            if (immediate || !Application.isPlaying)
            {
                _moveTween?.Kill();
                _scaleTween?.Kill();
                transform.position = targetPos;
                transform.localScale = targetScale;
                return;
            }

            _moveTween?.Kill();
            _scaleTween?.Kill();
            _moveTween = transform.DOMove(targetPos, selectionDuration)
                .SetEase(selected ? Ease.OutBack : Ease.OutCubic);
            _scaleTween = transform.DOScale(targetScale, selectionDuration)
                .SetEase(Ease.OutQuad);
        }

        public void PlayInvalidFeedback()
        {
            if (!Application.isPlaying)
                return;

            Transform target = view != null ? view.VisualRoot : transform;
            _shakeTween?.Kill();
            target.localPosition = Vector3.zero;
            _shakeTween = target.DOShakePosition(0.24f, new Vector3(0.11f, 0f, 0f), 18, 0f, false, true)
                .OnComplete(() =>
                {
                    if (target != null)
                        target.localPosition = Vector3.zero;
                });
        }

        public void PlaySpawnEntrance(float delaySeconds = 0f)
        {
            if (!Application.isPlaying)
                return;

            _scaleTween?.Kill();
            transform.position = _restPosition;
            transform.localScale = Vector3.one * (_restScale * 0.78f);
            _scaleTween = transform.DOScale(Vector3.one * _restScale, 0.24f)
                .SetDelay(delaySeconds)
                .SetEase(Ease.OutBack);
        }

        public void PlayCompletedPulse()
        {
            if (!Application.isPlaying)
                return;

            _scaleTween?.Kill();
            transform.localScale = Vector3.one * _restScale;
            _scaleTween = transform.DOPunchScale(Vector3.one * (_restScale * 0.08f), 0.32f, 4, 0.6f)
                .OnComplete(() => transform.localScale = Vector3.one * _restScale);
        }

        public void BeginPourState()
        {
            _isPouring = true;
            _isSelected = false;
            if (view != null)
            {
                view.SetSelectionGlow(false, immediate: true);
                view.UpdateShadowForLift(1f, immediate: true);
                view.SetSorting(PouringSortingLayer, 10);
            }
        }

        public void EndPourState()
        {
            _isPouring = false;
            ApplyRestingSorting();
            if (view != null)
                view.UpdateShadowForLift(_isSelected ? 1f : 0f, immediate: true);
        }

        public void ApplyRestingSorting()
        {
            if (view != null)
                view.SetSorting(DefaultSortingLayer, _baseSortingOrder);
        }

        public void KillActiveTweens(bool resetToRest = true)
        {
            _moveTween?.Kill();
            _moveTween = null;
            _scaleTween?.Kill();
            _scaleTween = null;
            _rotateTween?.Kill();
            _rotateTween = null;
            _shakeTween?.Kill();
            _shakeTween = null;

            if (view != null)
            {
                view.KillTweens();
                if (view.VisualRoot != transform)
                    view.VisualRoot.localPosition = Vector3.zero;
            }

            if (resetToRest)
            {
                _isSelected = false;
                _isPouring = false;
                ApplyRestingSorting();
                transform.position = _restPosition;
                transform.localScale = Vector3.one * _restScale;
                transform.localRotation = Quaternion.identity;
                if (liquidController != null)
                    liquidController.SetTiltAndWave(0f, 0f, 1f);
                if (view != null)
                    view.SetSelectionGlow(false, immediate: true);
            }
        }

        public Vector3 GetSpoutWorldPosition(bool pourRight)
        {
            if (view != null)
            {
                Transform spout = pourRight ? view.RightPourSpout : view.LeftPourSpout;
                if (spout != null)
                    return spout.position;
            }
            Vector3 localOffset = new Vector3(pourRight ? 0.68f : -0.68f, 1.54f, 0f);
            return transform.TransformPoint(localOffset);
        }

        public Vector3 GetMouthWorldPosition()
        {
            if (view != null && view.MouthCenter != null)
                return view.MouthCenter.position;
            return transform.TransformPoint(new Vector3(0f, 1.48f, 0f));
        }

        public Vector3 GetLiquidSurfaceWorldPosition(float fill01)
        {
            float localY = liquidController != null ? liquidController.GetSurfaceLocalY(fill01) : 0f;
            return transform.TransformPoint(new Vector3(0f, localY, 0f));
        }
    }
}
