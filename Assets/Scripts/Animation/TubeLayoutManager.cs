using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortIt.Animation
{
    /// <summary>
    /// Computes responsive 1-row / 2-row / 3-row portrait positions and scales for N tubes,
    /// supporting dynamic Add-a-Tube expansion cleanly within top/bottom HUD margins.
    /// </summary>
    public sealed class TubeLayoutManager : MonoBehaviour
    {
        public struct LayoutSlot
        {
            public Vector3 Position;
            public float UniformScale;
        }

        [Header("Reference Tube Dimensions (at Scale 1.0)")]
        [SerializeField] private float tubeWorldWidth = 1.66f;
        [SerializeField] private float tubeWorldHeight = 3.55f;

        [Header("Margins & Spacing")]
        [SerializeField] private float horizontalMarginRatio = 0.075f;
        [SerializeField] private float topHudMarginRatio = 0.17f;
        [SerializeField] private float bottomHudMarginRatio = 0.16f;
        [SerializeField] private float horizontalGapUnits = 0.40f;
        [SerializeField] private float verticalGapUnits = 0.68f;
        [SerializeField] private float maxRowSpanWorld = 12.2f;
        [SerializeField] private float maxTubeScale = 0.92f;
        [SerializeField] private float minTubeScale = 0.42f;

        private readonly List<LayoutSlot> _slots = new List<LayoutSlot>(16);

        public IReadOnlyList<LayoutSlot> ComputeLayout(int tubeCount, Camera cam = null)
        {
            _slots.Clear();
            if (tubeCount <= 0)
                return _slots;

            Camera activeCam = cam != null ? cam : Camera.main;
            float camHeight = activeCam != null && activeCam.orthographic
                ? activeCam.orthographicSize * 2f
                : 14.4f;
            float aspect = activeCam != null && activeCam.aspect > 0.1f
                ? activeCam.aspect
                : (9f / 16f);
            return ComputeLayout(tubeCount, camHeight, aspect, activeCam != null ? activeCam.transform.position : Vector3.zero);
        }

        public IReadOnlyList<LayoutSlot> ComputeLayout(int tubeCount, float camHeight, float aspect, Vector3 camCenter)
        {
            _slots.Clear();
            if (tubeCount <= 0)
                return _slots;

            camCenter.z = 0f;
            float camWidth = Mathf.Max(2f, camHeight * Mathf.Max(0.25f, aspect));

            // Keep horizontal playfield compact on wide tablets while using generous margins on narrow 19.5:9 / 20:9 screens
            float usableWidth = Mathf.Min(camWidth * (1f - horizontalMarginRatio * 2f), maxRowSpanWorld);
            float topRatio = aspect > 0.85f ? 0.19f : topHudMarginRatio;
            float botRatio = aspect > 0.85f ? 0.18f : bottomHudMarginRatio;

            float topOffset = camHeight * topRatio;
            float bottomOffset = camHeight * botRatio;
            float usableHeight = Mathf.Max(2f, camHeight - topOffset - bottomOffset);
            float verticalCenterOffset = (bottomOffset - topOffset) * 0.5f;

            int rowCount = ChooseRowCount(tubeCount);
            int maxCols = Mathf.CeilToInt((float)tubeCount / rowCount);

            float adaptiveGapX = Mathf.Clamp(usableWidth * 0.045f, 0.16f, horizontalGapUnits);
            float adaptiveGapY = Mathf.Clamp(usableHeight * 0.055f, 0.28f, verticalGapUnits);

            float scaleX = (usableWidth - adaptiveGapX * Mathf.Max(0, maxCols - 1)) / Mathf.Max(0.1f, maxCols * tubeWorldWidth);
            float scaleY = (usableHeight - adaptiveGapY * Mathf.Max(0, rowCount - 1)) / Mathf.Max(0.1f, rowCount * tubeWorldHeight);
            float uniformScale = Mathf.Clamp(Mathf.Min(scaleX, scaleY), minTubeScale, maxTubeScale);

            float cellWidth = tubeWorldWidth * uniformScale + Mathf.Min(adaptiveGapX, adaptiveGapX * Mathf.Max(0.75f, uniformScale));
            float cellHeight = tubeWorldHeight * uniformScale + Mathf.Min(adaptiveGapY, adaptiveGapY * Mathf.Max(0.75f, uniformScale));

            float totalGridHeight = (rowCount - 1) * cellHeight;
            int assigned = 0;

            for (int row = 0; row < rowCount; row++)
            {
                int remainingRows = rowCount - row;
                int remainingTubes = tubeCount - assigned;
                int colsInThisRow = Mathf.CeilToInt((float)remainingTubes / remainingRows);

                float rowWidth = (colsInThisRow - 1) * cellWidth;
                float startX = camCenter.x - rowWidth * 0.5f;
                float y = camCenter.y + verticalCenterOffset + (totalGridHeight * 0.5f - row * cellHeight);

                for (int col = 0; col < colsInThisRow; col++)
                {
                    float x = startX + col * cellWidth;
                    _slots.Add(new LayoutSlot
                    {
                        Position = new Vector3(x, y, 0f),
                        UniformScale = uniformScale
                    });
                    assigned++;
                }
            }

            return _slots;
        }

        private static int ChooseRowCount(int tubeCount)
        {
            if (tubeCount <= 4)
                return 1;
            if (tubeCount <= 10)
                return 2;
            return 3;
        }
    }
}
