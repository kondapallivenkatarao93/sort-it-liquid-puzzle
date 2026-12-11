using System.Collections.Generic;
using NUnit.Framework;
using SortIt.Animation;
using UnityEngine;

namespace SortIt.Tests.EditMode
{
    public sealed class UXAndResponsivenessTests
    {
        [Test]
        public void TubeLayoutManager_FitsWithoutClippingOrOverlapAcrossAllAspectRatios()
        {
            var go = new GameObject("LayoutTest");
            try
            {
                var layout = go.AddComponent<TubeLayoutManager>();
                const float camHeight = 14.4f;
                const float halfTubeW = 0.83f;
                const float halfTubeH = 1.78f;

                var aspects = new[]
                {
                    (name: "16:9 Portrait", aspect: 9f / 16f),
                    (name: "18:9 Portrait", aspect: 9f / 18f),
                    (name: "19.5:9 Portrait", aspect: 9f / 19.5f),
                    (name: "20:9 Portrait", aspect: 9f / 20f),
                    (name: "Tablet 3:4 Portrait", aspect: 3f / 4f),
                    (name: "Tablet 4:3 Landscape", aspect: 4f / 3f)
                };

                int[] tubeCounts = { 4, 6, 8, 10, 12 };

                foreach (var profile in aspects)
                {
                    float halfCamW = (camHeight * profile.aspect) * 0.5f;
                    float halfCamH = camHeight * 0.5f;

                    foreach (int count in tubeCounts)
                    {
                        IReadOnlyList<TubeLayoutManager.LayoutSlot> slots = layout.ComputeLayout(count, camHeight, profile.aspect, Vector3.zero);
                        Assert.AreEqual(count, slots.Count, $"Mismatch count on {profile.name}");

                        for (int i = 0; i < slots.Count; i++)
                        {
                            var s = slots[i];
                            Assert.Greater(s.UniformScale, 0.35f, $"Scale too small on {profile.name} for {count} tubes");

                            float extX = halfTubeW * s.UniformScale;
                            float extY = halfTubeH * s.UniformScale;
                            Assert.LessOrEqual(Mathf.Abs(s.Position.x) + extX, halfCamW + 0.05f,
                                $"Tube {i} clipped horizontally on {profile.name} ({count} tubes)");
                            Assert.LessOrEqual(Mathf.Abs(s.Position.y) + extY, halfCamH + 0.05f,
                                $"Tube {i} clipped vertically on {profile.name} ({count} tubes)");

                            for (int j = i + 1; j < slots.Count; j++)
                            {
                                var other = slots[j];
                                float dx = Mathf.Abs(s.Position.x - other.Position.x);
                                float dy = Mathf.Abs(s.Position.y - other.Position.y);
                                bool overlapX = dx < (extX * 2f - 0.02f);
                                bool overlapY = dy < (extY * 2f - 0.02f);
                                Assert.IsFalse(overlapX && overlapY,
                                    $"Tubes {i} and {j} overlapped on {profile.name} ({count} tubes)");
                            }
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PourController_DurationScalesStrictlyWithTransferredUnits()
        {
            var go = new GameObject("PourTimingTest");
            try
            {
                var pour = go.AddComponent<PourController>();
                float d1 = pour.EstimateDurationForUnits(1);
                float d2 = pour.EstimateDurationForUnits(2);
                float d3 = pour.EstimateDurationForUnits(3);
                float d4 = pour.EstimateDurationForUnits(4);

                Assert.Greater(d1, 0.3f);
                Assert.Greater(d2, d1 + 0.1f);
                Assert.Greater(d3, d2 + 0.1f);
                Assert.Greater(d4, d3 + 0.1f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
