using System.Collections.Generic;
using UnityEngine;

namespace SortIt.Animation
{
    /// <summary>
    /// Procedural quadratic Bezier liquid ribbon connecting pouring tube spout to destination surface.
    /// Zero allocations per frame once initialized.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class LiquidStreamView : MonoBehaviour
    {
        private const int CurveSegments = 18;

        [SerializeField] private MeshFilter meshFilter;
        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private LiquidMaterialController materialController;
        [SerializeField] private string sortingLayerName = "PourStream";
        [SerializeField] private int sortingOrder = 4;

        private readonly List<Vector3> _vertices = new List<Vector3>((CurveSegments + 1) * 2);
        private readonly List<Color> _colors = new List<Color>((CurveSegments + 1) * 2);
        private readonly List<Vector2> _uv0 = new List<Vector2>((CurveSegments + 1) * 2);
        private readonly List<Vector2> _uv1 = new List<Vector2>((CurveSegments + 1) * 2);
        private readonly List<int> _triangles = new List<int>(CurveSegments * 6);

        private Mesh _mesh;

        private void Awake()
        {
            EnsureInitialized();
            Hide();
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

            if (meshRenderer != null)
            {
                meshRenderer.sortingLayerID = SortingLayer.NameToID(sortingLayerName);
                meshRenderer.sortingOrder = sortingOrder;
            }

            if (_mesh == null)
            {
                _mesh = new Mesh { name = "PourBezierStreamMesh" };
                _mesh.MarkDynamic();
                if (meshFilter != null)
                    meshFilter.sharedMesh = _mesh;
            }
        }

        public void Hide()
        {
            if (meshRenderer != null)
                meshRenderer.enabled = false;
            if (_mesh != null)
                _mesh.Clear();
        }

        public void UpdateStream(Vector3 startWorld, Vector3 endWorld, Color srgbColor, float baseHalfWidth = 0.095f)
        {
            EnsureInitialized();
            if (meshRenderer != null)
                meshRenderer.enabled = true;

            _vertices.Clear();
            _colors.Clear();
            _uv0.Clear();
            _uv1.Clear();
            _triangles.Clear();

            // Gravity-bent control point between spout and destination mouth/surface
            float dx = endWorld.x - startWorld.x;
            Vector3 controlWorld = new Vector3(
                startWorld.x + dx * 0.58f,
                Mathf.Max(startWorld.y, endWorld.y) - Mathf.Abs(startWorld.y - endWorld.y) * 0.12f,
                0f);

            Color vertexWhite = Color.white;
            for (int i = 0; i <= CurveSegments; i++)
            {
                float t = (float)i / CurveSegments;
                Vector3 pos = EvalQuadraticBezier(startWorld, controlWorld, endWorld, t);
                Vector3 tangent = EvalQuadraticBezierTangent(startWorld, controlWorld, endWorld, t).normalized;
                if (tangent.sqrMagnitude < 0.0001f)
                    tangent = Vector3.down;

                Vector3 normal = new Vector3(-tangent.y, tangent.x, 0f);
                // Taper slightly as liquid speeds up downward
                float taper = Mathf.Lerp(1.05f, 0.72f, t);
                float hw = Mathf.Max(0.005f, baseHalfWidth * taper);

                Vector3 localLeft = transform.InverseTransformPoint(pos - normal * hw);
                Vector3 localRight = transform.InverseTransformPoint(pos + normal * hw);
                localLeft.z = 0f;
                localRight.z = 0f;

                _vertices.Add(localLeft);
                _vertices.Add(localRight);

                _colors.Add(vertexWhite);
                _colors.Add(vertexWhite);

                _uv0.Add(new Vector2(0.08f, 1f - t));
                _uv0.Add(new Vector2(0.92f, 1f - t));

                _uv1.Add(new Vector2(0f, 1f - t));
                _uv1.Add(new Vector2(0f, 1f - t));
            }

            for (int i = 0; i < CurveSegments; i++)
            {
                int row0 = i * 2;
                int row1 = row0 + 2;

                // CW winding facing -Z camera
                _triangles.Add(row0);
                _triangles.Add(row0 + 1);
                _triangles.Add(row1);

                _triangles.Add(row0 + 1);
                _triangles.Add(row1 + 1);
                _triangles.Add(row1);
            }

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uv0);
            _mesh.SetUVs(1, _uv1);
            _mesh.SetTriangles(_triangles, 0, true);
            _mesh.RecalculateBounds();

            if (materialController != null)
                materialController.ApplyStreamState(srgbColor, 0.94f);
        }

        private static Vector3 EvalQuadraticBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            float omt = 1f - t;
            return omt * omt * p0 + 2f * omt * t * p1 + t * t * p2;
        }

        private static Vector3 EvalQuadraticBezierTangent(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            float omt = 1f - t;
            return 2f * omt * (p1 - p0) + 2f * t * (p2 - p1);
        }
    }
}
