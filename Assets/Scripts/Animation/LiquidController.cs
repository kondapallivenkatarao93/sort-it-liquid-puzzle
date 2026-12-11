using System.Collections.Generic;
using SortIt.Data;
using UnityEngine;

namespace SortIt.Animation
{
    /// <summary>
    /// Controls the rounded-bottom stacked liquid mesh and shader properties inside a Tube prefab.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class LiquidController : MonoBehaviour
    {
        [SerializeField] private MeshFilter meshFilter;
        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private LiquidMaterialController materialController;

        private readonly List<LiquidLayerSlice> _slices = new List<LiquidLayerSlice>(8);
        private LiquidMeshGenerator _meshGenerator;
        private Mesh _mesh;

        private float _currentFill01;
        private float _currentTiltAngle;
        private float _extraWaveAmplitude;
        private float _bubbleBoost = 1f;
        private bool _dirty;

        public float CurrentFill01 => _currentFill01;
        public float CurrentTiltAngle => _currentTiltAngle;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                if (Application.isPlaying)
                    Destroy(_mesh);
                else
                    DestroyImmediate(_mesh);
                _mesh = null;
            }
        }

        public void EnsureInitialized()
        {
            if (meshFilter == null)
                meshFilter = GetComponent<MeshFilter>();
            if (meshRenderer == null)
                meshRenderer = GetComponent<MeshRenderer>();
            if (materialController == null)
                materialController = GetComponent<LiquidMaterialController>();

            if (_meshGenerator == null)
                _meshGenerator = new LiquidMeshGenerator();

            if (_mesh == null)
            {
                _mesh = new Mesh
                {
                    name = "DynamicLiquidMesh"
                };
                _mesh.MarkDynamic();
                if (meshFilter != null)
                    meshFilter.sharedMesh = _mesh;
            }
        }

        /// <summary>
        /// Sets the liquid layers from a TubeData snapshot (merging adjacent equal colors cleanly).
        /// </summary>
        public void SetFromTubeData(TubeData tube, LiquidPaletteConfig palette, float tiltAngleDegrees = 0f)
        {
            EnsureInitialized();
            _slices.Clear();

            if (tube == null || tube.IsEmpty || tube.Capacity <= 0)
            {
                _currentFill01 = 0f;
                _currentTiltAngle = tiltAngleDegrees;
                RebuildNow();
                return;
            }

            float cap = tube.Capacity;
            int count = tube.FillCount;
            int runStart = 0;

            while (runStart < count)
            {
                LiquidColor colorId = tube.GetUnitAt(runStart);
                int runEnd = runStart + 1;
                while (runEnd < count && tube.GetUnitAt(runEnd) == colorId)
                    runEnd++;

                Color c = palette != null
                    ? palette.GetBaseColor(colorId)
                    : LiquidPaletteConfig.GetDefaultEntry(colorId).baseColor;

                _slices.Add(new LiquidLayerSlice
                {
                    Color = ToVertexColorSpace(c),
                    FillStart01 = runStart / cap,
                    FillEnd01 = runEnd / cap,
                    IsTopSurface = runEnd == count
                });

                runStart = runEnd;
            }

            _currentFill01 = count / cap;
            _currentTiltAngle = tiltAngleDegrees;
            RebuildNow();
        }

        /// <summary>
        /// Sets explicit fractional slices (e.g., mid-pour animation where top layer grows or drains smoothly).
        /// </summary>
        public void SetFractionalSlices(IReadOnlyList<LiquidLayerSlice> slices, float tiltAngleDegrees, float extraWave = 0f, float bubbleBoost = 1f)
        {
            EnsureInitialized();
            _slices.Clear();

            float topFill = 0f;
            if (slices != null)
            {
                for (int i = 0; i < slices.Count; i++)
                {
                    LiquidLayerSlice slice = slices[i];
                    if (slice.FillEnd01 - slice.FillStart01 <= 0.0005f)
                        continue;
                    slice.Color = ToVertexColorSpace(slice.Color);
                    _slices.Add(slice);
                    if (slice.FillEnd01 > topFill)
                        topFill = slice.FillEnd01;
                }
            }

            _currentFill01 = Mathf.Clamp01(topFill);
            _currentTiltAngle = tiltAngleDegrees;
            _extraWaveAmplitude = extraWave;
            _bubbleBoost = bubbleBoost;
            RebuildNow();
        }

        public void SetTiltAndWave(float tiltAngleDegrees, float extraWaveAmplitude = 0f, float bubbleBoost = 1f)
        {
            _currentTiltAngle = tiltAngleDegrees;
            _extraWaveAmplitude = extraWaveAmplitude;
            _bubbleBoost = bubbleBoost;
            _dirty = true;
        }

        public void RebuildNow()
        {
            EnsureInitialized();
            _meshGenerator.BuildMesh(_mesh, _slices, _currentTiltAngle);
            if (materialController != null)
                materialController.ApplyVisualState(_currentFill01, _currentTiltAngle, _extraWaveAmplitude, _bubbleBoost);
            _dirty = false;
        }

        public float GetSurfaceLocalY(float fill01)
        {
            EnsureInitialized();
            return _meshGenerator.GetSurfaceYAtFill01(fill01);
        }

        /// <summary>
        /// Ensures Mesh vertex colors match MaterialPropertyBlock gamma-to-linear conversion under Linear URP.
        /// </summary>
        public static Color ToVertexColorSpace(Color srgbColor)
        {
            return QualitySettings.activeColorSpace == ColorSpace.Linear
                ? srgbColor.linear
                : srgbColor;
        }

        private void LateUpdate()
        {
            if (_dirty)
                RebuildNow();
        }
    }
}
