using System;
using System.IO;
using SortIt.Data;
using UnityEditor;
using UnityEngine;

namespace SortIt.Editor
{
    /// <summary>
    /// Generates high-resolution SDF-antialiased 2D art sprites, UI 9-slice panels, icons,
    /// backgrounds, VFX textures, and glass tube materials matching the project art direction.
    /// </summary>
    public static class ArtAssetGenerator
    {
        [MenuItem("Sort It/Generate Art Assets And Glass Materials")]
        public static void GenerateAll()
        {
            EnsureFolders();

            GenerateTubeSprites();
            GenerateBackgrounds();
            GenerateVfxSprites();
            GenerateUiSpritesAndIcons();

            AssetDatabase.Refresh();
            ConfigureSpriteImporters();
            CreateGlassMaterials();
            UpdateLiquidPaletteAsset();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ArtAssetGenerator] Generated all tube, liquid VFX, background, UI sprites, icons, and glass materials.");
        }

        private static void GenerateTubeSprites()
        {
            const int w = 768;
            const int h = 1536;

            // Tube normalized dimensions matching TubeView / LiquidMeshGenerator proportions:
            // Inner liquid region halfWidth = 0.355 (world 0.710) with bottom arc centerY = 0.495 (world -1.010).
            // Outer glass wall halfWidth = 0.415 (world 0.830), flaring smoothly to 0.450 (world 0.900) at top lip.
            var bodyTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var hiTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var glowTex = new Texture2D(w, h, TextureFormat.RGBA32, false);

            Color[] bodyPx = new Color[w * h];
            Color[] hiPx = new Color[w * h];
            Color[] glowPx = new Color[w * h];

            // Coordinates in normalized aspect-preserved space: x in [-0.5, 0.5], y in [0, 2.0]
            const float halfInner = 0.355f;
            const float halfOuter = 0.415f;
            float centerY = 0.08f + halfOuter;
            float topBodyY = 1.78f;

            for (int py = 0; py < h; py++)
            {
                float ny = (py + 0.5f) / h * 2.0f; // 0..2
                float neckFlare = SmoothStep(topBodyY - 0.09f, topBodyY, ny) * (1f - SmoothStep(topBodyY, topBodyY + 0.03f, ny));
                float flaredOuter = halfOuter + neckFlare * 0.035f;

                for (int px = 0; px < w; px++)
                {
                    float nx = (px + 0.5f) / w - 0.5f; // -0.5..0.5
                    int idx = py * w + px;

                    float sdOuter = SignedDistOpenTube(nx, ny, flaredOuter, centerY, topBodyY);
                    float sdInner = SignedDistOpenTube(nx, ny, halfInner, centerY, topBodyY);

                    // 1. Crystal-clear Glass Body with sapphire outer rim & icy bevel wall
                    float insideOuter = SmoothCoverage(sdOuter, 0.008f);
                    float insideInner = SmoothCoverage(sdInner, 0.007f);
                    float wallBand = Mathf.Clamp01(insideOuter - insideInner);

                    float absX = Mathf.Abs(nx) / flaredOuter;
                    float edgeFresnel = Mathf.Pow(Mathf.Clamp01(absX), 3.0f);
                    float bottomCurvature = ny < centerY
                        ? SmoothStep(halfInner * 0.3f, flaredOuter, Mathf.Sqrt(nx * nx + (ny - centerY) * (ny - centerY)))
                        : 0f;

                    Color glassInterior = new Color(
                        0.68f,
                        0.87f,
                        1.0f,
                        (0.035f + 0.11f * Mathf.Max(edgeFresnel, bottomCurvature * 0.8f)) * insideInner);

                    // Double-tone refractive borosilicate glass wall (deep azure outer -> bright ice inner bevel)
                    float innerWallEdge = Mathf.Exp(-Mathf.Pow(sdInner / 0.011f, 2f));
                    Color wallTint = Color.Lerp(
                        new Color(0.56f, 0.80f, 1.0f, 0.54f),
                        new Color(0.88f, 0.96f, 1.0f, 0.72f),
                        Mathf.Clamp01(innerWallEdge * 0.85f));

                    // Subtle underside shadow directly beneath protruding rim collar
                    float collarShadow = SmoothStep(topBodyY - 0.08f, topBodyY - 0.01f, ny) * 0.25f * insideOuter;
                    wallTint = Color.Lerp(wallTint, new Color(0.28f, 0.48f, 0.82f, wallTint.a), collarShadow);

                    // Crisp outer sapphire-ice contour stroke
                    float outerStroke = Mathf.Exp(-Mathf.Pow(sdOuter / 0.0065f, 2f)) * (ny <= topBodyY + 0.01f ? 1f : 0f);
                    Color strokeCol = new Color(0.74f, 0.92f, 1.0f, 0.88f * outerStroke);

                    Color bodyCol = AlphaBlend(glassInterior, new Color(wallTint.r, wallTint.g, wallTint.b, wallTint.a * wallBand));
                    bodyCol = AlphaBlend(bodyCol, strokeCol);
                    bodyCol.a *= Mathf.Clamp01(1f - SmoothStep(topBodyY - 0.015f, topBodyY + 0.015f, ny));
                    bodyPx[idx] = bodyCol;

                    // 2. Silky Multi-Tiered Glass Highlights Overlay (front of liquid)
                    float leftWindowStreak = Mathf.Exp(-Mathf.Pow((nx + halfInner * 0.52f) / 0.068f, 2f))
                                           * SmoothStep(centerY - halfInner * 0.35f, centerY + 0.10f, ny)
                                           * (1f - SmoothStep(topBodyY - 0.14f, topBodyY - 0.03f, ny));
                    float thinLeftGlint = Mathf.Exp(-Mathf.Pow((nx + halfInner * 0.78f) / 0.014f, 2f))
                                        * SmoothStep(centerY - halfInner * 0.15f, centerY + 0.14f, ny)
                                        * (1f - SmoothStep(topBodyY - 0.10f, topBodyY - 0.02f, ny));
                    float rightStreak = Mathf.Exp(-Mathf.Pow((nx - halfInner * 0.82f) / 0.016f, 2f))
                                      * SmoothStep(centerY - halfInner * 0.25f, centerY + 0.12f, ny)
                                      * (1f - SmoothStep(topBodyY - 0.16f, topBodyY - 0.03f, ny));

                    // Luminous rounded-bottom glass crescent bounce reflection
                    float distFromBottomCenter = Mathf.Sqrt(nx * nx + (ny - centerY) * (ny - centerY));
                    float crescentBias = Mathf.Lerp(1.0f, 0.55f, SmoothStep(-0.15f, 0.30f, nx));
                    float bottomCrescent = Mathf.Exp(-Mathf.Pow((distFromBottomCenter - (halfInner + 0.024f)) / 0.014f, 2f))
                                         * (ny < centerY ? SmoothStep(0.01f, 0.18f, centerY - ny) * crescentBias : 0f);

                    float hiAlpha = Mathf.Clamp01((leftWindowStreak * 0.24f + thinLeftGlint * 0.62f + rightStreak * 0.34f + bottomCrescent * 0.68f) * insideOuter);
                    hiAlpha *= Mathf.Clamp01(1f - SmoothStep(topBodyY - 0.01f, topBodyY + 0.012f, ny));
                    hiPx[idx] = new Color(0.95f, 0.99f, 1.0f, hiAlpha);

                    // 3. Selection Glow (clean cyan-ice silhouette bloom hugging U-tube + flared top rim ellipse, zero internal seam)
                    float rimY = (ny - topBodyY) / 0.068f;
                    float rimX = nx / 0.455f;
                    float sdRimOval = (Mathf.Sqrt(rimX * rimX + rimY * rimY) - 1f) * 0.16f;
                    float glowSdf = Mathf.Min(sdOuter, sdRimOval);
                    float glowDist = Mathf.Max(0f, glowSdf);

                    float rimInnerY = (ny - topBodyY) / 0.036f;
                    float rimInnerX = nx / 0.355f;
                    float sdRimHole = (Mathf.Sqrt(rimInnerX * rimInnerX + rimInnerY * rimInnerY) - 1f) * 0.14f;
                    float combinedInner = Mathf.Min(sdInner, sdRimHole);
                    float insideCombinedInner = SmoothCoverage(combinedInner, 0.015f);

                    float edgeFadeX = 1f - SmoothStep(0.450f, 0.494f, Mathf.Abs(nx));
                    float edgeFadeY = SmoothStep(0.015f, 0.065f, ny) * (1f - SmoothStep(1.88f, 1.97f, ny));
                    float innerMask = Mathf.Clamp01(1f - insideCombinedInner * 0.86f);
                    float rimHug = Mathf.Exp(-Mathf.Pow(glowSdf / 0.014f, 2f)) * 0.65f;
                    float bloom = Mathf.Exp(-glowDist * 26.0f) * innerMask;

                    Color glowCol = Color.Lerp(new Color(0.18f, 0.88f, 1.0f, 1f), new Color(0.82f, 0.98f, 1.0f, 1f), Mathf.Clamp01(rimHug));
                    glowPx[idx] = new Color(glowCol.r, glowCol.g, glowCol.b, Mathf.Clamp01((bloom * 0.92f + rimHug * 0.55f) * edgeFadeX * edgeFadeY));
                }
            }

            bodyTex.SetPixels(bodyPx);
            bodyTex.Apply();
            SavePng(bodyTex, "Assets/Art/Tubes/TubeGlassBody.png");

            hiTex.SetPixels(hiPx);
            hiTex.Apply();
            SavePng(hiTex, "Assets/Art/Tubes/TubeGlassHighlights.png");

            glowTex.SetPixels(glowPx);
            glowTex.Apply();
            SavePng(glowTex, "Assets/Art/Tubes/TubeSelectionGlow.png");

            // 4. Sculpted 3D Glass Top Elliptical Rim (768x288 @ PPU 384 -> exact 2.0 x 0.75 world units)
            const int rimW = 768;
            const int rimH = 288;
            var rimTex = new Texture2D(rimW, rimH, TextureFormat.RGBA32, false);
            Color[] rimPx = new Color[rimW * rimH];
            for (int py = 0; py < rimH; py++)
            {
                float y = (py + 0.5f) / rimH * 2f - 1f; // -1..1
                for (int px = 0; px < rimW; px++)
                {
                    float x = (px + 0.5f) / rimW * 2f - 1f; // -1..1
                    // Outer flared collar ellipse rx=0.90 (world 0.90), ry=0.60; Inner cavity rx=0.71 (world 0.71), ry=0.33
                    float dOuter = Mathf.Sqrt((x / 0.90f) * (x / 0.90f) + (y / 0.60f) * (y / 0.60f)) - 1f;
                    float dInner = Mathf.Sqrt((x / 0.71f) * (x / 0.71f) + (y / 0.33f) * (y / 0.33f)) - 1f;

                    float insideOuterRim = SmoothCoverage(dOuter, 0.032f);
                    float insideHole = SmoothCoverage(dInner, 0.032f);
                    float rimMask = Mathf.Clamp01(insideOuterRim * (1f - insideHole));

                    // Faint cool sapphire glass interior inside mouth hole
                    Color holeColor = new Color(0.58f, 0.80f, 1.0f, insideHole * (0.04f + 0.08f * Mathf.Clamp01(y * 0.5f + 0.5f)));

                    // Torus vertical bevel & front glass lip ridge
                    float frontLip = Mathf.Exp(-Mathf.Pow((y + 0.42f) / 0.14f, 2f)) * (1f - Mathf.Pow(x * 0.9f, 2f));
                    float backCrest = Mathf.Exp(-Mathf.Pow((y - 0.44f) / 0.14f, 2f)) * (1f - Mathf.Pow(x * 0.9f, 2f));
                    float leftArcGlint = Mathf.Exp(-Mathf.Pow((x + 0.48f) / 0.22f, 2f)) * Mathf.Exp(-Mathf.Pow((y - 0.08f) / 0.36f, 2f));
                    float rightArcGlint = Mathf.Exp(-Mathf.Pow((x - 0.52f) / 0.18f, 2f)) * Mathf.Exp(-Mathf.Pow((y + 0.28f) / 0.22f, 2f));

                    float outerStroke = Mathf.Exp(-Mathf.Pow(dOuter / 0.025f, 2f));
                    float innerStroke = Mathf.Exp(-Mathf.Pow(dInner / 0.024f, 2f));

                    Color rimTint = Color.Lerp(
                        new Color(0.62f, 0.84f, 1.0f, 1f),
                        new Color(0.92f, 0.98f, 1.0f, 1f),
                        Mathf.Clamp01(0.45f + frontLip * 0.55f + backCrest * 0.45f));

                    float ringAlpha = Mathf.Clamp01(rimMask * 0.82f + (outerStroke + innerStroke) * 0.42f);
                    Color rimCol = AlphaBlend(holeColor, new Color(rimTint.r, rimTint.g, rimTint.b, ringAlpha));
                    float spec = Mathf.Clamp01((frontLip * 0.55f + leftArcGlint * 0.65f + rightArcGlint * 0.45f + backCrest * 0.40f) * rimMask);
                    rimCol = AlphaBlend(rimCol, new Color(1f, 1f, 1f, spec * 0.78f));

                    // Outer soft sapphire contour darkening very tip for crisp separation
                    rimCol = AlphaBlend(rimCol, new Color(0.68f, 0.89f, 1.0f, outerStroke * 0.45f));
                    rimPx[py * rimW + px] = rimCol;
                }
            }
            rimTex.SetPixels(rimPx);
            rimTex.Apply();
            SavePng(rimTex, "Assets/Art/Tubes/TubeTopRim.png");

            // 5. Grounded Contact Shadow (768x288 @ PPU 384)
            var shadowTex = new Texture2D(rimW, rimH, TextureFormat.RGBA32, false);
            Color[] shadowPx = new Color[rimW * rimH];
            for (int py = 0; py < rimH; py++)
            {
                float y = (py + 0.5f) / rimH * 2f - 1f;
                for (int px = 0; px < rimW; px++)
                {
                    float x = (px + 0.5f) / rimW * 2f - 1f;
                    float r = Mathf.Sqrt((x / 0.78f) * (x / 0.78f) + (y / 0.56f) * (y / 0.56f));
                    float ambient = Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f) * 0.52f;
                    float contact = Mathf.Pow(Mathf.Clamp01(1f - r * 1.45f), 2.4f) * 0.36f;
                    shadowPx[py * rimW + px] = new Color(0.03f, 0.02f, 0.14f, Mathf.Clamp01(ambient + contact));
                }
            }
            shadowTex.SetPixels(shadowPx);
            shadowTex.Apply();
            SavePng(shadowTex, "Assets/Art/Tubes/TubeShadow.png");

            UnityEngine.Object.DestroyImmediate(bodyTex);
            UnityEngine.Object.DestroyImmediate(hiTex);
            UnityEngine.Object.DestroyImmediate(glowTex);
            UnityEngine.Object.DestroyImmediate(rimTex);
            UnityEngine.Object.DestroyImmediate(shadowTex);
        }

        private static void GenerateBackgrounds()
        {
            const int w = 1080;
            const int h = 1920;

            // Soft Blue-to-Purple Atmospheric Alchemy Backdrop (calm behind tubes so liquid colors dominate cleanly)
            var bgTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];

            Color deepTop = Hex("#12194D");
            Color midBlue = Hex("#223F9C");
            Color midViolet = Hex("#3F247D");
            Color stageDeep = Hex("#170E3C");

            // Deterministic delicate bokeh orbs & micro sparkles
            var rng = new System.Random(4201);
            Vector4[] orbs = new Vector4[26];
            for (int i = 0; i < orbs.Length; i++)
            {
                orbs[i] = new Vector4(
                    (float)rng.NextDouble(),
                    0.22f + (float)rng.NextDouble() * 0.74f,
                    0.025f + (float)rng.NextDouble() * 0.085f,
                    0.025f + (float)rng.NextDouble() * 0.055f);
            }

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h; // 0 bottom .. 1 top
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    // Continuous C1-smooth gradient (zero discontinuous horizon seam)
                    float tTop = SmoothStep(0.52f, 1.0f, v);
                    float tBot = 1f - SmoothStep(0.0f, 0.30f, v);
                    Color midBlend = Color.Lerp(midViolet, midBlue, SmoothStep(0.24f, 0.62f, v));
                    Color baseCol = Color.Lerp(midBlend, deepTop, tTop);
                    baseCol = Color.Lerp(baseCol, stageDeep, tBot);

                    // Soft arched sanctuary skylight aura behind top center (subtle low-contrast atmospheric light)
                    float wx = (u - 0.5f) / 0.34f;
                    float wy = (v - 0.64f) / 0.22f;
                    float archDist = v > 0.64f
                        ? Mathf.Sqrt(wx * wx + wy * wy)
                        : Mathf.Max(Mathf.Abs(wx), (0.38f - v) / 0.26f);
                    float archGlow = Mathf.Pow(Mathf.Clamp01(1f - archDist), 1.6f) * 0.16f * SmoothStep(0.32f, 0.52f, v);
                    baseCol += new Color(0.24f, 0.54f, 1.0f, 0f) * archGlow;

                    // Subtle curved frosted tabletop bench sheen under tubes (no harsh stripe!)
                    float centerWeight = Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.48f, 2f));
                    float stageBloom = Mathf.Exp(-Mathf.Pow((v - 0.245f) / 0.032f, 2f)) * 0.18f * centerWeight;
                    float tableSoftReflect = Mathf.Exp(-Mathf.Pow((v - 0.18f) / 0.09f, 2f)) * 0.08f * centerWeight;
                    baseCol += new Color(0.50f, 0.42f, 0.96f, 0f) * (stageBloom + tableSoftReflect);

                    // Soft atmospheric vignette framing edges so central puzzle area glows cleanly
                    float vig = Mathf.Pow(Mathf.Clamp01(Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.52f)) * 1.12f), 2.1f);
                    baseCol *= Mathf.Lerp(1f, 0.62f, vig);

                    // Soft bokeh glow motes
                    for (int o = 0; o < orbs.Length; o++)
                    {
                        float d = Vector2.Distance(new Vector2(u, v * 1.77f), new Vector2(orbs[o].x, orbs[o].y * 1.77f));
                        if (d < orbs[o].z)
                        {
                            float falloff = Mathf.Pow(1f - d / orbs[o].z, 2.2f) * orbs[o].w;
                            baseCol += new Color(0.52f, 0.76f, 1.0f, 0f) * falloff;
                        }
                    }

                    baseCol.a = 1f;
                    px[y * w + x] = baseCol;
                }
            }

            bgTex.SetPixels(px);
            bgTex.Apply();
            SavePng(bgTex, "Assets/Art/Backgrounds/AlchemyLabBackground.png");
            UnityEngine.Object.DestroyImmediate(bgTex);
        }

        private static void GenerateVfxSprites()
        {
            // 1. Soft radial glow particle
            var glow = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            var px = new Color[128 * 128];
            for (int y = 0; y < 128; y++)
            {
                float ny = (y + 0.5f) / 64f - 1f;
                for (int x = 0; x < 128; x++)
                {
                    float nx = (x + 0.5f) / 64f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
                    px[y * 128 + x] = new Color(1f, 1f, 1f, a);
                }
            }
            glow.SetPixels(px);
            glow.Apply();
            SavePng(glow, "Assets/Art/VFX/SoftParticle.png");
            UnityEngine.Object.DestroyImmediate(glow);

            // 2. Bubble sprite
            var bubble = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++)
            {
                float ny = (y + 0.5f) / 64f - 1f;
                for (int x = 0; x < 128; x++)
                {
                    float nx = (x + 0.5f) / 64f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float circle = SmoothCoverage(r - 0.85f, 0.06f);
                    float rim = Mathf.Exp(-Mathf.Pow((r - 0.74f) / 0.11f, 2f));
                    float spec = Mathf.Exp(-Mathf.Pow(Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.34f, 0.36f)) / 0.18f, 2f));
                    float alpha = Mathf.Clamp01(circle * (0.18f + rim * 0.65f + spec * 0.90f));
                    px[y * 128 + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            bubble.SetPixels(px);
            bubble.Apply();
            SavePng(bubble, "Assets/Art/VFX/BubbleSprite.png");
            UnityEngine.Object.DestroyImmediate(bubble);

            // 3. Droplet sprite
            var drop = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++)
            {
                float ny = (y + 0.5f) / 64f - 1f;
                for (int x = 0; x < 128; x++)
                {
                    float nx = (x + 0.5f) / 64f - 1f;
                    // Teardrop: narrower at top (ny > 0), round at bottom (ny < 0)
                    float taper = Mathf.Lerp(1.0f, 0.18f, Mathf.Clamp01((ny + 0.45f) / 1.2f));
                    float dx = nx / Mathf.Max(0.12f, taper * 0.62f);
                    float dy = (ny + 0.15f) / 0.75f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - 1f;
                    float mask = SmoothCoverage(d, 0.08f);
                    float shine = Mathf.Exp(-Mathf.Pow(Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.18f, -0.2f)) / 0.22f, 2f));
                    drop.SetPixel(x, y, new Color(1f, 1f, 1f, mask * (0.85f + shine * 0.15f)));
                }
            }
            drop.Apply();
            SavePng(drop, "Assets/Art/VFX/DropletSprite.png");
            UnityEngine.Object.DestroyImmediate(drop);

            // 4. Rounded confetti particle
            var conf = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            {
                float ny = (y + 0.5f) / 32f - 1f;
                for (int x = 0; x < 64; x++)
                {
                    float nx = (x + 0.5f) / 32f - 1f;
                    float sd = RoundedBoxSDF(nx, ny, 0.75f, 0.48f, 0.14f);
                    conf.SetPixel(x, y, new Color(1f, 1f, 1f, SmoothCoverage(sd, 0.08f)));
                }
            }
            conf.Apply();
            SavePng(conf, "Assets/Art/VFX/ConfettiSprite.png");
            UnityEngine.Object.DestroyImmediate(conf);

            // 5. Splash ring
            var ring = new Texture2D(256, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++)
            {
                float ny = (y + 0.5f) / 64f - 1f;
                for (int x = 0; x < 256; x++)
                {
                    float nx = (x + 0.5f) / 128f - 1f;
                    float d = Mathf.Sqrt((nx / 0.85f) * (nx / 0.85f) + (ny / 0.70f) * (ny / 0.70f));
                    float a = Mathf.Exp(-Mathf.Pow((d - 0.75f) / 0.14f, 2f));
                    ring.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            ring.Apply();
            SavePng(ring, "Assets/Art/VFX/SplashRingSprite.png");
            UnityEngine.Object.DestroyImmediate(ring);
        }

        private static void GenerateUiSpritesAndIcons()
        {
            // Glossy 9-slice rounded button / card base (white-tinted so UI Image.color tints cleanly)
            var btn = new Texture2D(256, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++)
            {
                float ny = (y + 0.5f) / 64f - 1f;
                float uY = (y + 0.5f) / 128f;
                for (int x = 0; x < 256; x++)
                {
                    float nx = (x + 0.5f) / 128f - 1f;
                    // Box SDF in aspect-corrected space
                    float sd = RoundedBoxSDF(nx * 2f, ny, 1.88f, 0.86f, 0.34f);
                    float body = SmoothCoverage(sd, 0.03f);
                    // Vertical glossy gradient + top specular highlight + subtle bottom rim shadow
                    float shade = Mathf.Lerp(0.78f, 1.0f, uY);
                    float topGloss = Mathf.Exp(-Mathf.Pow((uY - 0.78f) / 0.16f, 2f)) * 0.25f;
                    float borderHighlight = Mathf.Exp(-Mathf.Pow(sd / 0.045f, 2f)) * 0.28f;
                    float val = Mathf.Clamp01(shade + topGloss + borderHighlight);
                    btn.SetPixel(x, y, new Color(val, val, val, body));
                }
            }
            btn.Apply();
            SavePng(btn, "Assets/Art/Sprites/GlossyRoundedButton.png");
            UnityEngine.Object.DestroyImmediate(btn);

            // Dark translucent modal panel 9-slice
            var panel = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            for (int y = 0; y < 256; y++)
            {
                float ny = (y + 0.5f) / 128f - 1f;
                float uY = (y + 0.5f) / 256f;
                for (int x = 0; x < 256; x++)
                {
                    float nx = (x + 0.5f) / 128f - 1f;
                    float sd = RoundedBoxSDF(nx, ny, 0.90f, 0.90f, 0.20f);
                    float body = SmoothCoverage(sd, 0.025f);
                    float border = Mathf.Exp(-Mathf.Pow((sd + 0.015f) / 0.020f, 2f)) * body;
                    Color fill = Color.Lerp(new Color(0.11f, 0.09f, 0.30f, 0.94f), new Color(0.20f, 0.14f, 0.48f, 0.94f), uY);
                    Color borderCol = new Color(0.56f, 0.44f, 1.0f, 0.85f * border);
                    Color outCol = AlphaBlend(new Color(fill.r, fill.g, fill.b, fill.a * body), borderCol);
                    panel.SetPixel(x, y, outCol);
                }
            }
            panel.Apply();
            SavePng(panel, "Assets/Art/Sprites/GlossyDarkPanel.png");
            UnityEngine.Object.DestroyImmediate(panel);

            // Circle badge
            var circle = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++)
            {
                float ny = (y + 0.5f) / 64f - 1f;
                for (int x = 0; x < 128; x++)
                {
                    float nx = (x + 0.5f) / 64f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny) - 0.90f;
                    float m = SmoothCoverage(d, 0.04f);
                    float v = Mathf.Lerp(0.84f, 1.0f, (ny + 1f) * 0.5f);
                    circle.SetPixel(x, y, new Color(v, v, v, m));
                }
            }
            circle.Apply();
            SavePng(circle, "Assets/Art/Sprites/CircleBadge.png");
            UnityEngine.Object.DestroyImmediate(circle);

            // Generate crisp white SDF icons (tintable in UI)
            GenerateIconStar("Assets/Art/Icons/Icon_StarFilled.png", true);
            GenerateIconStar("Assets/Art/Icons/Icon_StarEmpty.png", false);
            GenerateIconPlay("Assets/Art/Icons/Icon_Play.png");
            GenerateIconPause("Assets/Art/Icons/Icon_Pause.png");
            GenerateIconUndo("Assets/Art/Icons/Icon_Undo.png");
            GenerateIconRestart("Assets/Art/Icons/Icon_Restart.png");
            GenerateIconAddTube("Assets/Art/Icons/Icon_AddTube.png");
            GenerateIconHome("Assets/Art/Icons/Icon_Home.png");
            GenerateIconSettings("Assets/Art/Icons/Icon_Settings.png");
            GenerateIconLevels("Assets/Art/Icons/Icon_Levels.png");
            GenerateIconLock("Assets/Art/Icons/Icon_Lock.png");
            GenerateIconSound("Assets/Art/Icons/Icon_SoundOn.png", false);
            GenerateIconSound("Assets/Art/Icons/Icon_SoundOff.png", true);
            GenerateIconMusic("Assets/Art/Icons/Icon_MusicOn.png", false);
            GenerateIconMusic("Assets/Art/Icons/Icon_MusicOff.png", true);
            GenerateIconHint("Assets/Art/Icons/Icon_Hint.png");
            GenerateIconCheck("Assets/Art/Icons/Icon_Check.png");
            GenerateIconClose("Assets/Art/Icons/Icon_Close.png");
        }

        private static void GenerateIconStar(string path, bool filled)
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            {
                float py = (y + 0.5f) / (s * 0.5f) - 1f;
                for (int x = 0; x < s; x++)
                {
                    float px = (x + 0.5f) / (s * 0.5f) - 1f;
                    float d = StarSDF(px, py, 0.78f, 0.42f);
                    float a = filled ? SmoothCoverage(d, 0.04f) : Mathf.Exp(-Mathf.Pow(d / 0.06f, 2f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            SavePng(tex, path);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void GenerateIconPlay(string path)
        {
            RenderIcon(path, (x, y) =>
            {
                float d = TriangleSDF(x - 0.08f, y, new Vector2(-0.46f, -0.56f), new Vector2(-0.46f, 0.56f), new Vector2(0.56f, 0f));
                return SmoothCoverage(d - 0.04f, 0.04f);
            });
        }

        private static void GenerateIconPause(string path)
        {
            RenderIcon(path, (x, y) =>
            {
                float d1 = RoundedBoxSDF(x + 0.28f, y, 0.16f, 0.55f, 0.06f);
                float d2 = RoundedBoxSDF(x - 0.28f, y, 0.16f, 0.55f, 0.06f);
                return Mathf.Max(SmoothCoverage(d1, 0.04f), SmoothCoverage(d2, 0.04f));
            });
        }

        private static void GenerateIconUndo(string path)
        {
            RenderIcon(path, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float ring = Mathf.Abs(r - 0.46f) - 0.10f;
                float angle = Mathf.Atan2(y, x);
                bool cut = angle > 0.75f && angle < 2.25f;
                float arc = cut ? 1f : ring;
                float arrow = TriangleSDF(x, y, new Vector2(-0.62f, 0.25f), new Vector2(-0.22f, 0.55f), new Vector2(-0.18f, 0.05f)) - 0.02f;
                return SmoothCoverage(Mathf.Min(arc, arrow), 0.04f);
            });
        }

        private static void GenerateIconRestart(string path)
        {
            RenderIcon(path, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float ring = Mathf.Abs(r - 0.48f) - 0.10f;
                float angle = Mathf.Atan2(y, x);
                bool cut = angle > 0.2f && angle < 1.1f;
                float arc = cut ? 1f : ring;
                float arrow = TriangleSDF(x, y, new Vector2(0.58f, 0.18f), new Vector2(0.18f, 0.54f), new Vector2(0.18f, 0.06f)) - 0.02f;
                return SmoothCoverage(Mathf.Min(arc, arrow), 0.04f);
            });
        }

        private static void GenerateIconAddTube(string path)
        {
            RenderIcon(path, (x, y) =>
            {
                float tubeOuter = SignedDistOpenTube(x + 0.16f, y + 0.7f, 0.22f, 0.30f, 1.25f);
                float tubeInner = SignedDistOpenTube(x + 0.16f, y + 0.7f, 0.14f, 0.30f, 1.25f);
                float tubeWall = Mathf.Max(tubeOuter, -tubeInner);
                float rim = RoundedBoxSDF(x + 0.16f, y - 0.55f, 0.27f, 0.06f, 0.03f);
                float plusH = RoundedBoxSDF(x - 0.36f, y + 0.22f, 0.24f, 0.07f, 0.03f);
                float plusV = RoundedBoxSDF(x - 0.36f, y + 0.22f, 0.07f, 0.24f, 0.03f);
                return SmoothCoverage(Mathf.Min(Mathf.Min(tubeWall, rim), Mathf.Min(plusH, plusV)), 0.04f);
            });
        }

        private static void GenerateIconHome(string path)
        {
            RenderIcon(path, (x, y) =>
            {
                float roof = TriangleSDF(x, y, new Vector2(-0.68f, 0.04f), new Vector2(0f, 0.66f), new Vector2(0.68f, 0.04f)) - 0.03f;
                float body = RoundedBoxSDF(x, y + 0.26f, 0.44f, 0.36f, 0.06f);
                float door = RoundedBoxSDF(x, y + 0.40f, 0.14f, 0.22f, 0.03f);
                return SmoothCoverage(Mathf.Min(roof, Mathf.Max(body, -door)), 0.04f);
            });
        }

        private static void GenerateIconSettings(string path)
        {
            RenderIcon(path, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float a = Mathf.Atan2(y, x);
                float teeth = Mathf.Cos(a * 8f) * 0.10f;
                float gearOuter = r - (0.52f + teeth);
                float gearHole = 0.24f - r;
                return SmoothCoverage(Mathf.Max(gearOuter, gearHole), 0.04f);
            });
        }

        private static void GenerateIconLevels(string path)
        {
            RenderIcon(path, (x, y) =>
            {
                float d = 1f;
                for (int row = -1; row <= 1; row++)
                {
                    float dot = Mathf.Sqrt((x + 0.46f) * (x + 0.46f) + (y - row * 0.36f) * (y - row * 0.36f)) - 0.11f;
                    float bar = RoundedBoxSDF(x - 0.16f, y - row * 0.36f, 0.38f, 0.09f, 0.05f);
                    d = Mathf.Min(d, Mathf.Min(dot, bar));
                }
                return SmoothCoverage(d, 0.04f);
            });
        }

        private static void GenerateIconLock(string path)
        {
            RenderIcon(path, (x, y) =>
            {
                float body = RoundedBoxSDF(x, y + 0.24f, 0.48f, 0.38f, 0.10f);
                float shackleOuter = Mathf.Sqrt(x * x + Mathf.Max(0f, y - 0.14f) * Mathf.Max(0f, y - 0.14f)) - 0.34f;
                float shackleInner = 0.20f - Mathf.Sqrt(x * x + Mathf.Max(0f, y - 0.14f) * Mathf.Max(0f, y - 0.14f));
                float shackle = y >= 0.02f ? Mathf.Max(shackleOuter, shackleInner) : 1f;
                return SmoothCoverage(Mathf.Min(body, shackle), 0.04f);
            });
        }

        private static void GenerateIconSound(string path, bool muted)
        {
            RenderIcon(path, (x, y) =>
            {
                float cone = TriangleSDF(x, y, new Vector2(-0.48f, 0f), new Vector2(0.08f, 0.52f), new Vector2(0.08f, -0.52f));
                float box = RoundedBoxSDF(x + 0.38f, y, 0.22f, 0.24f, 0.05f);
                float d = Mathf.Min(cone, box);
                if (!muted)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(0.10f, 0f));
                    float arc1 = Mathf.Abs(r - 0.34f) - 0.05f;
                    float arc2 = Mathf.Abs(r - 0.56f) - 0.05f;
                    if (x > 0.18f && Mathf.Abs(y) < r * 0.85f)
                        d = Mathf.Min(d, Mathf.Min(arc1, arc2));
                }
                else
                {
                    float cross1 = SegmentSDF(new Vector2(x, y), new Vector2(0.24f, -0.26f), new Vector2(0.66f, 0.26f)) - 0.07f;
                    float cross2 = SegmentSDF(new Vector2(x, y), new Vector2(0.24f, 0.26f), new Vector2(0.66f, -0.26f)) - 0.07f;
                    d = Mathf.Min(d, Mathf.Min(cross1, cross2));
                }
                return SmoothCoverage(d, 0.04f);
            });
        }

        private static void GenerateIconMusic(string path, bool muted)
        {
            RenderIcon(path, (x, y) =>
            {
                float head1 = Mathf.Sqrt(Mathf.Pow((x + 0.28f) / 0.20f, 2f) + Mathf.Pow((y + 0.40f) / 0.16f, 2f)) - 1f;
                float head2 = Mathf.Sqrt(Mathf.Pow((x - 0.28f) / 0.20f, 2f) + Mathf.Pow((y + 0.28f) / 0.16f, 2f)) - 1f;
                float stem1 = SegmentSDF(new Vector2(x, y), new Vector2(-0.14f, -0.36f), new Vector2(-0.14f, 0.48f)) - 0.06f;
                float stem2 = SegmentSDF(new Vector2(x, y), new Vector2(0.42f, -0.24f), new Vector2(0.42f, 0.58f)) - 0.06f;
                float beam = SegmentSDF(new Vector2(x, y), new Vector2(-0.16f, 0.46f), new Vector2(0.44f, 0.56f)) - 0.08f;
                float d = Mathf.Min(Mathf.Min(head1 * 0.18f, head2 * 0.18f), Mathf.Min(beam, Mathf.Min(stem1, stem2)));
                if (muted)
                {
                    float slash = SegmentSDF(new Vector2(x, y), new Vector2(-0.56f, -0.56f), new Vector2(0.56f, 0.56f)) - 0.07f;
                    d = Mathf.Min(d, slash);
                }
                return SmoothCoverage(d, 0.04f);
            });
        }

        private static void GenerateIconHint(string path)
        {
            RenderIcon(path, (x, y) =>
            {
                float bulb = Mathf.Sqrt(x * x + (y - 0.16f) * (y - 0.16f)) - 0.40f;
                float neck = RoundedBoxSDF(x, y + 0.28f, 0.22f, 0.20f, 0.05f);
                float baseTip = RoundedBoxSDF(x, y + 0.52f, 0.15f, 0.08f, 0.04f);
                return SmoothCoverage(Mathf.Min(bulb, Mathf.Min(neck, baseTip)), 0.04f);
            });
        }

        private static void GenerateIconCheck(string path)
        {
            RenderIcon(path, (x, y) =>
            {
                float s1 = SegmentSDF(new Vector2(x, y), new Vector2(-0.48f, -0.02f), new Vector2(-0.12f, -0.38f)) - 0.11f;
                float s2 = SegmentSDF(new Vector2(x, y), new Vector2(-0.12f, -0.38f), new Vector2(0.52f, 0.38f)) - 0.11f;
                return SmoothCoverage(Mathf.Min(s1, s2), 0.04f);
            });
        }

        private static void GenerateIconClose(string path)
        {
            RenderIcon(path, (x, y) =>
            {
                float s1 = SegmentSDF(new Vector2(x, y), new Vector2(-0.44f, -0.44f), new Vector2(0.44f, 0.44f)) - 0.11f;
                float s2 = SegmentSDF(new Vector2(x, y), new Vector2(-0.44f, 0.44f), new Vector2(0.44f, -0.44f)) - 0.11f;
                return SmoothCoverage(Mathf.Min(s1, s2), 0.04f);
            });
        }

        private static void RenderIcon(string path, Func<float, float, float> alphaFunc)
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f) / (s * 0.5f) - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f) / (s * 0.5f) - 1f;
                    float a = Mathf.Clamp01(alphaFunc(nx, ny));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            SavePng(tex, path);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void ConfigureSpriteImporters()
        {
            ConfigureSingleSprite("Assets/Art/Tubes/TubeGlassBody.png", 384f, Vector4.zero);
            ConfigureSingleSprite("Assets/Art/Tubes/TubeGlassHighlights.png", 384f, Vector4.zero);
            ConfigureSingleSprite("Assets/Art/Tubes/TubeSelectionGlow.png", 384f, Vector4.zero);
            ConfigureSingleSprite("Assets/Art/Tubes/TubeTopRim.png", 384f, Vector4.zero);
            ConfigureSingleSprite("Assets/Art/Tubes/TubeShadow.png", 384f, Vector4.zero);
            ConfigureSingleSprite("Assets/Art/Backgrounds/AlchemyLabBackground.png", 200f, Vector4.zero);
            ConfigureSingleSprite("Assets/Art/Sprites/GlossyRoundedButton.png", 100f, new Vector4(48, 48, 48, 48));
            ConfigureSingleSprite("Assets/Art/Sprites/GlossyDarkPanel.png", 100f, new Vector4(56, 56, 56, 56));
            ConfigureSingleSprite("Assets/Art/Sprites/CircleBadge.png", 100f, Vector4.zero);

            string[] vfxPaths =
            {
                "Assets/Art/VFX/SoftParticle.png",
                "Assets/Art/VFX/BubbleSprite.png",
                "Assets/Art/VFX/DropletSprite.png",
                "Assets/Art/VFX/ConfettiSprite.png",
                "Assets/Art/VFX/SplashRingSprite.png"
            };
            foreach (string p in vfxPaths) ConfigureSingleSprite(p, 100f, Vector4.zero);

            foreach (string file in Directory.GetFiles("Assets/Art/Icons", "*.png"))
            {
                ConfigureSingleSprite(file.Replace('\\', '/'), 100f, Vector4.zero);
            }
        }

        private static void ConfigureSingleSprite(string assetPath, float ppu, Vector4 border)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.spriteBorder = border;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        private static void UpdateLiquidPaletteAsset()
        {
            const string palettePath = "Assets/Data/Config/LiquidPaletteConfig.asset";
            LiquidPaletteConfig palette = AssetDatabase.LoadAssetAtPath<LiquidPaletteConfig>(palettePath);
            if (palette != null)
            {
                palette.ApplyDefaultEntries();
                EditorUtility.SetDirty(palette);
            }
        }

        private static void CreateGlassMaterials()
        {
            Shader spriteUnlit = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (spriteUnlit == null)
                spriteUnlit = Shader.Find("Sprites/Default");

            CreateOrUpdateMaterial("Assets/Materials/Glass/GlassTubeBodyMat.mat", spriteUnlit, Color.white);
            CreateOrUpdateMaterial("Assets/Materials/Glass/GlassHighlightsMat.mat", spriteUnlit, new Color(1f, 1f, 1f, 0.94f));
            CreateOrUpdateMaterial("Assets/Materials/Glass/TubeSelectionGlowMat.mat", spriteUnlit, new Color(0.45f, 0.95f, 1f, 1f));
            CreateOrUpdateMaterial("Assets/Materials/Glass/TubeShadowMat.mat", spriteUnlit, new Color(1f, 1f, 1f, 0.92f));
        }

        private static void CreateOrUpdateMaterial(string path, Shader shader, Color tint)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.color = tint;
            EditorUtility.SetDirty(mat);
        }

        private static float SignedDistOpenTube(float x, float y, float radius, float bottomCenterY, float topY)
        {
            if (y < bottomCenterY)
            {
                return Mathf.Sqrt(x * x + (y - bottomCenterY) * (y - bottomCenterY)) - radius;
            }
            float dx = Mathf.Abs(x) - radius;
            float dy = y - topY;
            if (dy > 0f)
                return Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + dy * dy);
            return dx;
        }

        private static float RoundedBoxSDF(float x, float y, float halfW, float halfH, float r)
        {
            float qx = Mathf.Abs(x) - (halfW - r);
            float qy = Mathf.Abs(y) - (halfH - r);
            float outD = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inD = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outD + inD - r;
        }

        private static float SegmentSDF(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude;
        }

        private static float TriangleSDF(float x, float y, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Vector2 p = new Vector2(x, y);
            Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
            Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(
                Vector2.Min(new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                            new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                            new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        private static float StarSDF(float x, float y, float outerR, float innerRatio)
        {
            // 5-point star SDF
            const float k1x = 0.80901699f;
            const float k1y = -0.58778525f;
            const float k2x = -0.80901699f;
            const float k2y = -0.58778525f;
            Vector2 p = new Vector2(Mathf.Abs(x), y);
            float d1 = 2f * Mathf.Max(k1x * p.x + k1y * p.y, 0f);
            p -= d1 * new Vector2(k1x, k1y);
            float d2 = 2f * Mathf.Max(k2x * p.x + k2y * p.y, 0f);
            p -= d2 * new Vector2(k2x, k2y);
            p.x = Mathf.Abs(p.x);
            p.y -= outerR;
            Vector2 ba = innerRatio * new Vector2(0.58778525f, 0.80901699f) * outerR - new Vector2(0f, outerR);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, outerR);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }

        private static float SmoothCoverage(float sdf, float aa)
        {
            return 1f - SmoothStep(-aa, aa, sdf);
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a));
            return t * t * (3f - 2f * t);
        }

        private static Color AlphaBlend(Color dst, Color src)
        {
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 0.0001f) return Color.clear;
            float r = (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA;
            float g = (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA;
            float b = (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA;
            return new Color(r, g, b, outA);
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }

        private static void SavePng(Texture2D tex, string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/Art/Tubes",
                "Assets/Art/Backgrounds",
                "Assets/Art/VFX",
                "Assets/Art/Sprites",
                "Assets/Art/Icons",
                "Assets/Materials/Glass"
            };
            foreach (string f in folders)
            {
                if (!Directory.Exists(f))
                    Directory.CreateDirectory(f);
            }
        }
    }
}
