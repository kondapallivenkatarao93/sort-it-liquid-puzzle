using System.Collections.Generic;
using NUnit.Framework;
using SortIt.Animation;
using UnityEngine;

namespace SortIt.Tests.EditMode
{
    public sealed class LiquidMeshGeneratorTests
    {
        [Test]
        public void BuildMesh_ClipsStrictlyInsideRoundedTubeAndConservesAreaAcrossTilts()
        {
            var generator = new LiquidMeshGenerator();
            var mesh = new Mesh();
            try
            {
                var slices = new List<LiquidLayerSlice>
                {
                    new LiquidLayerSlice { Color = Color.red, FillStart01 = 0.0f, FillEnd01 = 0.25f, IsTopSurface = false },
                    new LiquidLayerSlice { Color = Color.blue, FillStart01 = 0.25f, FillEnd01 = 0.50f, IsTopSurface = false },
                    new LiquidLayerSlice { Color = Color.green, FillStart01 = 0.50f, FillEnd01 = 0.75f, IsTopSurface = true }
                };

                float expectedArea = 0.75f * generator.FullLiquidArea;
                float[] tiltAngles = { -78f, -45f, 0f, 45f, 78f };

                foreach (float angle in tiltAngles)
                {
                    generator.BuildMesh(mesh, slices, angle);
                    Vector3[] verts = mesh.vertices;
                    Vector2[] uv0 = mesh.uv;
                    Vector2[] uv1 = mesh.uv2;
                    int[] tris = mesh.triangles;

                    Assert.Greater(verts.Length, 10, $"Expected vertices for tilt {angle}");
                    Assert.Greater(tris.Length, 12, $"Expected triangles for tilt {angle}");

                    // Verify every vertex is strictly inside rounded cavity & finite
                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 v = verts[i];
                        Assert.IsFalse(float.IsNaN(v.x) || float.IsNaN(v.y));
                        Assert.LessOrEqual(Mathf.Abs(v.x), generator.InnerRadius + 0.002f, $"Vertex X escaped wall at angle {angle}");
                        Assert.LessOrEqual(v.y, generator.CavityTopY + 0.002f);
                        Assert.GreaterOrEqual(v.y, generator.BottomApexY - 0.002f);

                        if (v.y < generator.BottomArcCenterY)
                        {
                            float radialDist = Vector2.Distance(new Vector2(v.x, v.y), new Vector2(0f, generator.BottomArcCenterY));
                            Assert.LessOrEqual(radialDist, generator.InnerRadius + 0.004f, $"Vertex escaped rounded bottom at angle {angle}");
                        }

                        Assert.GreaterOrEqual(uv0[i].x, -0.001f);
                        Assert.LessOrEqual(uv0[i].x, 1.001f);
                        Assert.GreaterOrEqual(uv1[i].y, -0.001f);
                        Assert.LessOrEqual(uv1[i].y, 1.001f);
                    }

                    // Verify triangle area matches exact target liquid volume
                    float totalArea = 0f;
                    for (int t = 0; t < tris.Length; t += 3)
                    {
                        Vector2 a = verts[tris[t]];
                        Vector2 b = verts[tris[t + 1]];
                        Vector2 c = verts[tris[t + 2]];
                        totalArea += Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) * 0.5f;
                    }

                    Assert.AreEqual(expectedArea, totalArea, 0.025f, $"Area conservation failed at tilt {angle}");
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void BuildMesh_EmptySlicesYieldsEmptyMesh()
        {
            var generator = new LiquidMeshGenerator();
            var mesh = new Mesh();
            try
            {
                generator.BuildMesh(mesh, new List<LiquidLayerSlice>(), 0f);
                Assert.AreEqual(0, mesh.vertexCount);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void BuildMesh_AllFillLevelsFromZeroToFourQuarters_StayStrictlyInsideTube()
        {
            var generator = new LiquidMeshGenerator();
            var mesh = new Mesh();
            try
            {
                float[] fills = { 0f, 0.25f, 0.50f, 0.75f, 1.0f };
                foreach (float fill in fills)
                {
                    var slices = new List<LiquidLayerSlice>();
                    if (fill > 0f)
                    {
                        slices.Add(new LiquidLayerSlice
                        {
                            Color = Color.cyan,
                            FillStart01 = 0f,
                            FillEnd01 = fill,
                            IsTopSurface = true
                        });
                    }

                    generator.BuildMesh(mesh, slices, 0f);
                    if (fill <= 0f)
                    {
                        Assert.AreEqual(0, mesh.vertexCount);
                        continue;
                    }

                    Vector3[] verts = mesh.vertices;
                    int[] tris = mesh.triangles;
                    Assert.Greater(verts.Length, 10, $"Expected vertices at fill {fill}");

                    float area = 0f;
                    for (int t = 0; t < tris.Length; t += 3)
                    {
                        Vector2 a = verts[tris[t]];
                        Vector2 b = verts[tris[t + 1]];
                        Vector2 c = verts[tris[t + 2]];
                        area += Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) * 0.5f;
                    }
                    Assert.AreEqual(fill * generator.FullLiquidArea, area, 0.025f, $"Area mismatch at fill {fill}");

                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 v = verts[i];
                        Assert.LessOrEqual(Mathf.Abs(v.x), generator.InnerRadius + 0.002f, $"Vertex X escaped at fill {fill}");
                        if (v.y < generator.BottomArcCenterY)
                        {
                            float radialDist = Vector2.Distance(new Vector2(v.x, v.y), new Vector2(0f, generator.BottomArcCenterY));
                            Assert.LessOrEqual(radialDist, generator.InnerRadius + 0.004f, $"Vertex escaped bottom arc at fill {fill}");
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void TubePrefabs_ShareSingleLiquidAndGlassMaterialsViaPropertyBlocks()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<TubeController>("Assets/Prefabs/Tube/TubePrefab.prefab");
            var palette = UnityEditor.AssetDatabase.LoadAssetAtPath<SortIt.Data.LiquidPaletteConfig>("Assets/Data/Config/LiquidPaletteConfig.asset");
            var sharedLiquidMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Liquid/LiquidMaterial.mat");

            Assert.IsNotNull(prefab);
            Assert.IsNotNull(palette);
            Assert.IsNotNull(sharedLiquidMat);

            var spawned = new List<TubeController>();
            try
            {
                var colors = new[]
                {
                    SortIt.Data.LiquidColor.CoralRed,
                    SortIt.Data.LiquidColor.Orange,
                    SortIt.Data.LiquidColor.GoldenYellow,
                    SortIt.Data.LiquidColor.EmeraldGreen,
                    SortIt.Data.LiquidColor.Cyan,
                    SortIt.Data.LiquidColor.RoyalBlue,
                    SortIt.Data.LiquidColor.Violet,
                    SortIt.Data.LiquidColor.Pink
                };

                var seenLiquidMats = new HashSet<Material>();
                for (int i = 0; i < colors.Length; i++)
                {
                    TubeController tc = Object.Instantiate(prefab);
                    tc.Initialize(i, i * 10);
                    var td = new SortIt.Data.TubeData(i, 4);
                    td.PushUnits(colors[i], 4);
                    tc.BindTubeData(td, palette, immediate: true);

                    Material mat = tc.View.LiquidRenderer.sharedMaterial;
                    Assert.AreSame(sharedLiquidMat, mat, $"Tube {i} instantiated a duplicate material instead of sharing LiquidMaterial.");
                    seenLiquidMats.Add(mat);
                    spawned.Add(tc);
                }

                Assert.AreEqual(1, seenLiquidMats.Count);
            }
            finally
            {
                for (int i = 0; i < spawned.Count; i++)
                {
                    if (spawned[i] != null)
                        Object.DestroyImmediate(spawned[i].gameObject);
                }
            }
        }
    }
}
