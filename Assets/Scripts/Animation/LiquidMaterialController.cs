using UnityEngine;

namespace SortIt.Animation
{
    /// <summary>
    /// Manages shared MaterialPropertyBlock updates for LiquidShader.shadergraph
    /// without instantiating per-renderer Material copies.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LiquidMaterialController : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int FillPercentId = Shader.PropertyToID("_FillPercent");
        private static readonly int GradientStrengthId = Shader.PropertyToID("_GradientStrength");
        private static readonly int WaveAmplitudeId = Shader.PropertyToID("_WaveAmplitude");
        private static readonly int WaveFrequencyId = Shader.PropertyToID("_WaveFrequency");
        private static readonly int WaveSpeedId = Shader.PropertyToID("_WaveSpeed");
        private static readonly int TiltAngleId = Shader.PropertyToID("_TiltAngle");
        private static readonly int EdgeHighlightId = Shader.PropertyToID("_EdgeHighlight");
        private static readonly int RefractionStrengthId = Shader.PropertyToID("_RefractionStrength");
        private static readonly int GlossIntensityId = Shader.PropertyToID("_GlossIntensity");
        private static readonly int BubbleIntensityId = Shader.PropertyToID("_BubbleIntensity");
        private static readonly int DepthGlowId = Shader.PropertyToID("_DepthGlow");
        private static readonly int TransparencyId = Shader.PropertyToID("_Transparency");

        [SerializeField] private Renderer targetRenderer;

        [Header("Default Shader Settings")]
        [SerializeField] private Color baseColorTint = Color.white;
        [SerializeField] [Range(0f, 1.5f)] private float gradientStrength = 0.72f;
        [SerializeField] [Range(0f, 0.08f)] private float baseWaveAmplitude = 0.015f;
        [SerializeField] [Range(1f, 20f)] private float waveFrequency = 7.2f;
        [SerializeField] [Range(0f, 12f)] private float waveSpeed = 3.8f;
        [SerializeField] [Range(0f, 2f)] private float edgeHighlight = 0.85f;
        [SerializeField] [Range(0f, 1.5f)] private float refractionStrength = 0.45f;
        [SerializeField] [Range(0f, 1.5f)] private float glossIntensity = 0.92f;
        [SerializeField] [Range(0f, 1.5f)] private float bubbleIntensity = 0.72f;
        [SerializeField] [Range(0f, 1.5f)] private float depthGlow = 0.72f;
        [SerializeField] [Range(0f, 1f)] private float transparency = 0.93f;

        private MaterialPropertyBlock _mpb;

        private MaterialPropertyBlock PropertyBlock
        {
            get
            {
                if (_mpb == null)
                    _mpb = new MaterialPropertyBlock();
                return _mpb;
            }
        }

        private void Awake()
        {
            if (targetRenderer == null)
                targetRenderer = GetComponent<Renderer>();
        }

        public void SetRenderer(Renderer rendererComponent)
        {
            targetRenderer = rendererComponent;
        }

        /// <summary>
        /// Applies dynamic animation shader parameters using MaterialPropertyBlock.
        /// </summary>
        public void ApplyVisualState(
            float fillPercent,
            float tiltAngleDegrees,
            float extraWaveAmplitude = 0f,
            float bubbleBoost = 1f,
            Color? overrideBaseColor = null)
        {
            if (targetRenderer == null)
                targetRenderer = GetComponent<Renderer>();
            if (targetRenderer == null)
                return;

            MaterialPropertyBlock block = PropertyBlock;
            targetRenderer.GetPropertyBlock(block);

            float dampenedWave = fillPercent <= 0.01f
                ? 0f
                : (baseWaveAmplitude + extraWaveAmplitude) * Mathf.Clamp01(fillPercent * 5f);

            block.SetColor(BaseColorId, overrideBaseColor ?? baseColorTint);
            block.SetFloat(FillPercentId, Mathf.Clamp01(fillPercent));
            block.SetFloat(GradientStrengthId, gradientStrength);
            block.SetFloat(WaveAmplitudeId, dampenedWave);
            block.SetFloat(WaveFrequencyId, waveFrequency);
            block.SetFloat(WaveSpeedId, waveSpeed);
            block.SetFloat(TiltAngleId, tiltAngleDegrees);
            block.SetFloat(EdgeHighlightId, edgeHighlight);
            block.SetFloat(RefractionStrengthId, refractionStrength);
            block.SetFloat(GlossIntensityId, glossIntensity);
            block.SetFloat(BubbleIntensityId, bubbleIntensity * Mathf.Max(0f, bubbleBoost));
            block.SetFloat(DepthGlowId, depthGlow);
            block.SetFloat(TransparencyId, transparency);

            targetRenderer.SetPropertyBlock(block);
        }

        /// <summary>
        /// Applies stream-specific parameters for the continuous single-color pour stream.
        /// </summary>
        public void ApplyStreamState(Color streamColor, float alpha = 0.95f)
        {
            if (targetRenderer == null)
                targetRenderer = GetComponent<Renderer>();
            if (targetRenderer == null)
                return;

            MaterialPropertyBlock block = PropertyBlock;
            targetRenderer.GetPropertyBlock(block);

            block.SetColor(BaseColorId, streamColor);
            block.SetFloat(FillPercentId, 1f);
            block.SetFloat(GradientStrengthId, 0.35f);
            block.SetFloat(WaveAmplitudeId, 0f);
            block.SetFloat(WaveFrequencyId, 6f);
            block.SetFloat(WaveSpeedId, 8f);
            block.SetFloat(TiltAngleId, 0f);
            block.SetFloat(EdgeHighlightId, 0.95f);
            block.SetFloat(RefractionStrengthId, 0.40f);
            block.SetFloat(GlossIntensityId, 1.05f);
            block.SetFloat(BubbleIntensityId, 0.20f);
            block.SetFloat(DepthGlowId, 0.45f);
            block.SetFloat(TransparencyId, Mathf.Clamp01(alpha));

            targetRenderer.SetPropertyBlock(block);
        }
    }
}
