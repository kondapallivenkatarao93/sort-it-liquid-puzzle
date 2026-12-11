using DG.Tweening;
using UnityEngine;

namespace SortIt.Animation
{
    /// <summary>
    /// Manages layered 2D glass sprites, selection halo, sorting orders, and subtle visual highlights on a tube.
    /// Kept independent from puzzle rules and UI scripts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TubeView : MonoBehaviour
    {
        [Header("VisualHierarchy")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private SpriteRenderer shadowRenderer;
        [SerializeField] private SpriteRenderer selectionGlowRenderer;
        [SerializeField] private SpriteRenderer glassBodyRenderer;
        [SerializeField] private MeshRenderer liquidRenderer;
        [SerializeField] private SpriteRenderer glassHighlightsRenderer;
        [SerializeField] private SpriteRenderer topRimRenderer;

        [Header("Anchor Transforms")]
        [SerializeField] private Transform leftPourSpout;
        [SerializeField] private Transform rightPourSpout;
        [SerializeField] private Transform mouthCenter;

        [Header("Colors & Glow")]
        [SerializeField] private Color normalRimTint = Color.white;
        [SerializeField] private Color completedRimTint = new Color(0.76f, 1f, 0.94f, 1f);
        [SerializeField] private float selectedGlowAlpha = 0.95f;
        [SerializeField] private float restShadowAlpha = 0.92f;
        [SerializeField] private float liftedShadowAlpha = 0.45f;

        private Tween _glowTween;
        private Tween _pulseTween;
        private Tween _shadowTween;
        private Vector3 _shadowRestLocalPos = new Vector3(0f, -1.86f, 0f);
        private bool _shadowCached;

        public Transform VisualRoot => visualRoot != null ? visualRoot : transform;
        public MeshRenderer LiquidRenderer => liquidRenderer;
        public Transform LeftPourSpout => leftPourSpout;
        public Transform RightPourSpout => rightPourSpout;
        public Transform MouthCenter => mouthCenter;

        private void OnDestroy()
        {
            KillTweens();
        }

        /// <summary>
        /// Assigns consistent layer & sub-ordering so liquid sits cleanly inside the translucent glass shell.
        /// </summary>
        public void SetSorting(string sortingLayerName, int baseOrder)
        {
            int layerId = SortingLayer.NameToID(sortingLayerName);
            ApplyRendererSorting(shadowRenderer, layerId, baseOrder);
            ApplyRendererSorting(selectionGlowRenderer, layerId, baseOrder + 1);
            ApplyRendererSorting(liquidRenderer, layerId, baseOrder + 2);
            ApplyRendererSorting(glassBodyRenderer, layerId, baseOrder + 3);
            ApplyRendererSorting(glassHighlightsRenderer, layerId, baseOrder + 4);
            ApplyRendererSorting(topRimRenderer, layerId, baseOrder + 5);
        }

        public void SetSelectionGlow(bool selected, bool immediate = false)
        {
            if (selectionGlowRenderer == null)
                return;

            _glowTween?.Kill();
            _pulseTween?.Kill();

            float targetAlpha = selected ? selectedGlowAlpha : 0f;
            Color c = selectionGlowRenderer.color;
            UpdateShadowForLift(selected ? 1f : 0f, immediate);

            if (selected)
                selectionGlowRenderer.enabled = true;

            if (immediate)
            {
                c.a = targetAlpha;
                selectionGlowRenderer.color = c;
                if (selected)
                    StartGlowPulse();
                else
                    selectionGlowRenderer.enabled = false;
                return;
            }

            _glowTween = selectionGlowRenderer.DOFade(targetAlpha, 0.16f)
                .SetEase(Ease.OutQuad)
                .OnComplete(() =>
                {
                    if (selected)
                        StartGlowPulse();
                    else
                        selectionGlowRenderer.enabled = false;
                });
        }

        public void UpdateShadowForLift(float liftNormalized, bool immediate = false)
        {
            if (shadowRenderer == null)
                return;

            Transform st = shadowRenderer.transform;
            if (!_shadowCached)
            {
                _shadowRestLocalPos = st.localPosition;
                _shadowCached = true;
            }

            float t = Mathf.Clamp01(liftNormalized);
            Vector3 targetScale = Vector3.one * Mathf.Lerp(1.0f, 0.80f, t);
            Vector3 targetLocalPos = _shadowRestLocalPos + new Vector3(0f, -0.34f * t, 0f);
            float targetAlpha = Mathf.Lerp(restShadowAlpha, liftedShadowAlpha, t);

            _shadowTween?.Kill();
            if (immediate || !Application.isPlaying)
            {
                st.localScale = targetScale;
                st.localPosition = targetLocalPos;
                Color sc = shadowRenderer.color;
                sc.a = targetAlpha;
                shadowRenderer.color = sc;
                return;
            }

            shadowRenderer.DOFade(targetAlpha, 0.17f).SetEase(Ease.OutQuad);
            st.DOScale(targetScale, 0.17f).SetEase(Ease.OutQuad);
            _shadowTween = st.DOLocalMove(targetLocalPos, 0.17f).SetEase(Ease.OutQuad);
        }

        public void SetCompletedTint(bool completed)
        {
            if (topRimRenderer != null)
                topRimRenderer.color = completed ? completedRimTint : normalRimTint;
            if (glassHighlightsRenderer != null)
                glassHighlightsRenderer.color = completed ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 1f, 1f, 0.92f);
        }

        public void KillTweens()
        {
            _glowTween?.Kill();
            _glowTween = null;
            _pulseTween?.Kill();
            _pulseTween = null;
            _shadowTween?.Kill();
            _shadowTween = null;
            if (shadowRenderer != null)
            {
                shadowRenderer.transform.DOKill();
                shadowRenderer.DOKill();
            }
        }

        private void StartGlowPulse()
        {
            if (selectionGlowRenderer == null || !Application.isPlaying)
                return;

            _pulseTween?.Kill();
            _pulseTween = selectionGlowRenderer.DOFade(selectedGlowAlpha * 0.68f, 0.7f)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo);
        }

        private static void ApplyRendererSorting(Renderer r, int sortingLayerId, int order)
        {
            if (r == null)
                return;
            r.sortingLayerID = sortingLayerId;
            r.sortingOrder = order;
        }
    }
}
