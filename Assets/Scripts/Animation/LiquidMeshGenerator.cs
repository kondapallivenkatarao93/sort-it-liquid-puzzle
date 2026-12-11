using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortIt.Animation
{
    /// <summary>
    /// Describes one colored horizontal layer in normalized tube fill range [FillStart01, FillEnd01].
    /// </summary>
    public struct LiquidLayerSlice
    {
        public Color Color;
        public float FillStart01;
        public float FillEnd01;
        public bool IsTopSurface;
    }

    /// <summary>
    /// Generates rounded-bottom U-tube liquid meshes with area-conserving tilted-gravity clipping.
    /// Zero heap allocations after initialization when writing into an existing Mesh.
    /// </summary>
    public sealed class LiquidMeshGenerator
    {
        public const float DefaultInnerRadius = 0.690f;
        public const float DefaultBottomArcCenterY = -1.010f;
        public const float DefaultFullFillTopY = 1.240f;
        public const float DefaultCavityTopY = 1.540f;
        private const int BottomArcSegments = 36;
        private const int SurfaceSubdivisions = 24;

        private readonly float _innerRadius;
        private readonly float _bottomArcCenterY;
        private readonly float _fullFillTopY;
        private readonly float _cavityTopY;
        private readonly float _bottomApexY;
        private readonly float _fullLiquidArea;

        private readonly List<Vector2> _cavityPoly = new List<Vector2>(32);
        private readonly List<Vector2> _clipWork = new List<Vector2>(40);
        private readonly List<Vector2> _bandRaw = new List<Vector2>(40);
        private readonly List<Vector2> _bandPoly = new List<Vector2>(64);

        private readonly List<Vector3> _vertices = new List<Vector3>(256);
        private readonly List<Color> _colors = new List<Color>(256);
        private readonly List<Vector2> _uv0 = new List<Vector2>(256);
        private readonly List<Vector2> _uv1 = new List<Vector2>(256);
        private readonly List<int> _triangles = new List<int>(512);

        public float InnerRadius => _innerRadius;
        public float BottomArcCenterY => _bottomArcCenterY;
        public float FullFillTopY => _fullFillTopY;
        public float CavityTopY => _cavityTopY;
        public float BottomApexY => _bottomApexY;
        public float FullLiquidArea => _fullLiquidArea;

        public LiquidMeshGenerator(
            float innerRadius = DefaultInnerRadius,
            float bottomArcCenterY = DefaultBottomArcCenterY,
            float fullFillTopY = DefaultFullFillTopY,
            float cavityTopY = DefaultCavityTopY)
        {
            _innerRadius = Mathf.Max(0.05f, innerRadius);
            _bottomArcCenterY = bottomArcCenterY;
            _fullFillTopY = fullFillTopY;
            _cavityTopY = Mathf.Max(fullFillTopY, cavityTopY);
            _bottomApexY = _bottomArcCenterY - _innerRadius;

            BuildCavityPolygon();
            _fullLiquidArea = ComputeClipBelowArea(_cavityPoly, Vector2.up, _fullFillTopY);
        }

        private void BuildCavityPolygon()
        {
            _cavityPoly.Clear();
            // Build CCW convex polygon: right top -> left top -> semicircular bottom -> right top
            _cavityPoly.Add(new Vector2(_innerRadius, _cavityTopY));
            _cavityPoly.Add(new Vector2(-_innerRadius, _cavityTopY));

            for (int i = 0; i <= BottomArcSegments; i++)
            {
                // Sweep angle from Pi (left) through 1.5*Pi (bottom) to 2*Pi (right)
                float t = (float)i / BottomArcSegments;
                float angle = Mathf.PI + t * Mathf.PI;
                float x = Mathf.Cos(angle) * _innerRadius;
                float y = _bottomArcCenterY + Mathf.Sin(angle) * _innerRadius;
                _cavityPoly.Add(new Vector2(x, y));
            }
        }

        /// <summary>
        /// Maps a normalized fill [0..1] to the world-local Y height at 0-degree tilt.
        /// Useful for splash particles and target fill coordinates.
        /// </summary>
        public float GetSurfaceYAtFill01(float fill01)
        {
            fill01 = Mathf.Clamp01(fill01);
            if (fill01 <= 0f)
                return _bottomApexY;

            return FindPlaneOffsetForArea(Vector2.up, fill01 * _fullLiquidArea);
        }

        /// <summary>
        /// Rebuilds the supplied Mesh from ordered bottom-to-top liquid slices at the given tilt angle.
        /// </summary>
        public void BuildMesh(Mesh mesh, IReadOnlyList<LiquidLayerSlice> slices, float tiltAngleDegrees)
        {
            if (mesh == null)
                throw new ArgumentNullException(nameof(mesh));

            _vertices.Clear();
            _colors.Clear();
            _uv0.Clear();
            _uv1.Clear();
            _triangles.Clear();

            if (slices == null || slices.Count == 0)
            {
                mesh.Clear();
                return;
            }

            float tiltRad = tiltAngleDegrees * Mathf.Deg2Rad;
            // In local tube space, world-UP (0, +1) transforms to (sin(tiltRad), cos(tiltRad))
            Vector2 gravityUp = new Vector2(Mathf.Sin(tiltRad), Mathf.Cos(tiltRad));

            for (int i = 0; i < slices.Count; i++)
            {
                LiquidLayerSlice slice = slices[i];
                float start01 = Mathf.Clamp01(slice.FillStart01);
                float end01 = Mathf.Clamp01(slice.FillEnd01);
                if (end01 - start01 <= 0.0005f)
                    continue;

                float sLow = FindPlaneOffsetForArea(gravityUp, start01 * _fullLiquidArea);
                float sHigh = FindPlaneOffsetForArea(gravityUp, end01 * _fullLiquidArea);
                if (sHigh - sLow <= 0.001f)
                    continue;

                AppendBandGeometry(slice, gravityUp, sLow, sHigh);
            }

            mesh.Clear();
            if (_vertices.Count == 0)
                return;

            mesh.SetVertices(_vertices);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uv0);
            mesh.SetUVs(1, _uv1);
            mesh.SetTriangles(_triangles, 0, true);
            mesh.RecalculateBounds();
        }

        private float FindPlaneOffsetForArea(Vector2 upDir, float targetArea)
        {
            float minS = float.MaxValue;
            float maxS = float.MinValue;
            for (int i = 0; i < _cavityPoly.Count; i++)
            {
                float d = Vector2.Dot(_cavityPoly[i], upDir);
                if (d < minS) minS = d;
                if (d > maxS) maxS = d;
            }

            if (targetArea <= 0.00001f)
                return minS;

            float totalCavityArea = ComputePolygonArea(_cavityPoly);
            if (targetArea >= totalCavityArea - 0.00001f)
                return maxS;

            float lo = minS;
            float hi = maxS;
            for (int iter = 0; iter < 26; iter++)
            {
                float mid = 0.5f * (lo + hi);
                float area = ComputeClipBelowArea(_cavityPoly, upDir, mid);
                if (area < targetArea)
                    lo = mid;
                else
                    hi = mid;
            }
            return 0.5f * (lo + hi);
        }

        private float ComputeClipBelowArea(List<Vector2> poly, Vector2 upDir, float maxOffset)
        {
            ClipHalfPlaneLessOrEqual(poly, upDir, maxOffset, _clipWork);
            return ComputePolygonArea(_clipWork);
        }

        private void AppendBandGeometry(LiquidLayerSlice slice, Vector2 gravityUp, float sLow, float sHigh)
        {
            const float MeniscusBandWorldHeight = 0.24f;

            if (slice.IsTopSurface && (sHigh - sLow) > MeniscusBandWorldHeight + 0.02f)
            {
                float sSplit = sHigh - MeniscusBandWorldHeight;
                AppendClippedSubBand(slice, gravityUp, sLow, sHigh, sLow, sSplit, isMeniscusSubBand: false);
                AppendClippedSubBand(slice, gravityUp, sLow, sHigh, sSplit, sHigh, isMeniscusSubBand: true);
                return;
            }

            AppendClippedSubBand(slice, gravityUp, sLow, sHigh, sLow, sHigh, isMeniscusSubBand: slice.IsTopSurface);
        }

        private void AppendClippedSubBand(
            LiquidLayerSlice slice,
            Vector2 gravityUp,
            float sliceLow,
            float sliceHigh,
            float clipLow,
            float clipHigh,
            bool isMeniscusSubBand)
        {
            // Clip cavity against s <= clipHigh, then s >= clipLow
            ClipHalfPlaneLessOrEqual(_cavityPoly, gravityUp, clipHigh, _clipWork);
            if (_clipWork.Count < 3)
                return;

            ClipHalfPlaneGreaterOrEqual(_clipWork, gravityUp, clipLow, _bandRaw);
            if (_bandRaw.Count < 3)
                return;

            SubdivideTopCutEdge(_bandRaw, gravityUp, clipHigh, _bandPoly);
            if (_bandPoly.Count < 3)
                return;

            Vector2 centroid = Vector2.zero;
            for (int i = 0; i < _bandPoly.Count; i++)
                centroid += _bandPoly[i];
            centroid /= _bandPoly.Count;

            int centroidIndex = _vertices.Count;
            AddVertex(centroid, slice.Color, gravityUp, sliceLow, sliceHigh, clipLow, clipHigh, slice.IsTopSurface, isMeniscusSubBand, isTopCutVertex: false);

            int firstRingIndex = _vertices.Count;
            float topTol = Mathf.Min(0.004f, (clipHigh - clipLow) * 0.15f);
            for (int i = 0; i < _bandPoly.Count; i++)
            {
                Vector2 p = _bandPoly[i];
                bool onTopEdge = isMeniscusSubBand && Vector2.Dot(p, gravityUp) >= clipHigh - topTol;
                AddVertex(p, slice.Color, gravityUp, sliceLow, sliceHigh, clipLow, clipHigh, slice.IsTopSurface, isMeniscusSubBand, onTopEdge);
            }

            int ringCount = _bandPoly.Count;
            for (int i = 0; i < ringCount; i++)
            {
                int next = (i + 1) % ringCount;
                // CW winding facing -Z camera
                _triangles.Add(centroidIndex);
                _triangles.Add(firstRingIndex + next);
                _triangles.Add(firstRingIndex + i);
            }
        }

        private void AddVertex(
            Vector2 p,
            Color color,
            Vector2 gravityUp,
            float sliceLow,
            float sliceHigh,
            float clipLow,
            float clipHigh,
            bool isTopSlice,
            bool isMeniscusSubBand,
            bool isTopCutVertex)
        {
            _vertices.Add(new Vector3(p.x, p.y, 0f));
            _colors.Add(color);

            float uv0x = Mathf.Clamp01((p.x + _innerRadius) / (2f * _innerRadius));
            float uv0y = Mathf.Clamp01((p.y - _bottomApexY) / Mathf.Max(0.01f, _fullFillTopY - _bottomApexY));
            _uv0.Add(new Vector2(uv0x, uv0y));

            float s = Vector2.Dot(p, gravityUp);
            float intraY = Mathf.Clamp01((s - sliceLow) / Mathf.Max(0.0001f, sliceHigh - sliceLow));

            // UV1.x encoding:
            //   0.00 -> buried lower slice
            //   0.25 -> lower body sub-band of a tall top slice
            //   0.35..1.00 -> exact vertical coordinate across constant-height top meniscus band (1.00 only on top cut)
            float topWeight;
            if (!isTopSlice)
                topWeight = 0f;
            else if (!isMeniscusSubBand)
                topWeight = 0.25f;
            else if (isTopCutVertex)
                topWeight = 1f;
            else
            {
                float mFrac = Mathf.Clamp01((s - clipLow) / Mathf.Max(0.0001f, clipHigh - clipLow));
                topWeight = Mathf.Lerp(0.35f, 0.99f, mFrac);
            }

            _uv1.Add(new Vector2(topWeight, intraY));
        }

        private void SubdivideTopCutEdge(List<Vector2> source, Vector2 gravityUp, float sHigh, List<Vector2> output)
        {
            output.Clear();
            int n = source.Count;
            const float edgeEps = 0.002f;

            for (int i = 0; i < n; i++)
            {
                Vector2 a = source[i];
                Vector2 b = source[(i + 1) % n];
                output.Add(a);

                bool aOnTop = Mathf.Abs(Vector2.Dot(a, gravityUp) - sHigh) <= edgeEps;
                bool bOnTop = Mathf.Abs(Vector2.Dot(b, gravityUp) - sHigh) <= edgeEps;
                if (aOnTop && bOnTop && Vector2.Distance(a, b) > 0.03f)
                {
                    for (int s = 1; s < SurfaceSubdivisions; s++)
                    {
                        float t = (float)s / SurfaceSubdivisions;
                        output.Add(Vector2.Lerp(a, b, t));
                    }
                }
            }
        }

        private static void ClipHalfPlaneLessOrEqual(List<Vector2> input, Vector2 normal, float limit, List<Vector2> output)
        {
            output.Clear();
            int count = input.Count;
            if (count == 0)
                return;

            Vector2 prev = input[count - 1];
            float prevDist = Vector2.Dot(prev, normal) - limit;
            bool prevInside = prevDist <= 0f;

            for (int i = 0; i < count; i++)
            {
                Vector2 curr = input[i];
                float currDist = Vector2.Dot(curr, normal) - limit;
                bool currInside = currDist <= 0f;

                if (currInside != prevInside)
                {
                    float denom = prevDist - currDist;
                    float t = Mathf.Abs(denom) > 1e-6f ? prevDist / denom : 0f;
                    output.Add(Vector2.Lerp(prev, curr, Mathf.Clamp01(t)));
                }

                if (currInside)
                    output.Add(curr);

                prev = curr;
                prevDist = currDist;
                prevInside = currInside;
            }
        }

        private static void ClipHalfPlaneGreaterOrEqual(List<Vector2> input, Vector2 normal, float limit, List<Vector2> output)
        {
            output.Clear();
            int count = input.Count;
            if (count == 0)
                return;

            Vector2 prev = input[count - 1];
            float prevDist = limit - Vector2.Dot(prev, normal);
            bool prevInside = prevDist <= 0f;

            for (int i = 0; i < count; i++)
            {
                Vector2 curr = input[i];
                float currDist = limit - Vector2.Dot(curr, normal);
                bool currInside = currDist <= 0f;

                if (currInside != prevInside)
                {
                    float denom = prevDist - currDist;
                    float t = Mathf.Abs(denom) > 1e-6f ? prevDist / denom : 0f;
                    output.Add(Vector2.Lerp(prev, curr, Mathf.Clamp01(t)));
                }

                if (currInside)
                    output.Add(curr);

                prev = curr;
                prevDist = currDist;
                prevInside = currInside;
            }
        }

        public static float ComputePolygonArea(IReadOnlyList<Vector2> poly)
        {
            int n = poly.Count;
            if (n < 3)
                return 0f;

            float twiceArea = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = poly[i];
                Vector2 p1 = poly[(i + 1) % n];
                twiceArea += p0.x * p1.y - p1.x * p0.y;
            }
            return Mathf.Abs(twiceArea) * 0.5f;
        }
    }
}
