#ifndef SORTIT_LIQUID_SHADER_FUNCTIONS_INCLUDED
#define SORTIT_LIQUID_SHADER_FUNCTIONS_INCLUDED

float SortIt_Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

// Outputs xyz = (darkOuterRing, lowerRefractiveGlow, topLeftSpecularDot) for crisp 3D cartoon bubbles
float3 SortIt_BubbleLayer3D(float2 uv, float timeVal, float scale, float speed, float radiusBase)
{
    float2 scaled = float2(uv.x * scale, uv.y * scale * 1.95 - timeVal * speed);
    float2 cell = floor(scaled);
    float2 local = frac(scaled) - 0.5;

    float rnd = SortIt_Hash21(cell);
    float activeMask = step(0.56, rnd);

    float wobble = sin(timeVal * 2.0 + rnd * 6.2831) * 0.08;
    float2 centerOffset = float2(
        (SortIt_Hash21(cell + 7.13) - 0.5) * 0.30 + wobble,
        (SortIt_Hash21(cell + 19.7) - 0.5) * 0.30);

    float2 rel = local - centerOffset;
    float d = length(rel);

    float r = radiusBase * lerp(0.58, 1.16, SortIt_Hash21(cell + 31.4));
    float circle = smoothstep(r * 1.03, r * 0.84, d);

    // Distinct dark silhouette ring + brighter jewel lower arc + crisp specular highlight orb
    float ringBand = smoothstep(r * 0.56, r * 0.88, d) * circle;
    float topShadow = ringBand * smoothstep(-r * 0.25, r * 0.55, rel.y) + circle * 0.16;
    float lowerBounce = ringBand * smoothstep(r * 0.15, -r * 0.55, rel.y) * 0.90;
    float spec = smoothstep(r * 0.40, r * 0.10, length(rel - float2(-r * 0.32, r * 0.32))) * circle;

    return float3(saturate(topShadow), saturate(lowerBounce), saturate(spec)) * activeMask;
}

void ComputeLiquidVertex_float(
    float3 ObjectPosition,
    float2 UV0,
    float2 UV1,
    float TimeVal,
    float WaveAmplitude,
    float WaveFrequency,
    float WaveSpeed,
    float TiltAngle,
    out float3 OutPosition)
{
    // Only top-cut vertices carry UV1.x >= 0.995
    float surfaceMask = step(0.992, UV1.x);
    float edgeFade = smoothstep(0.02, 0.18, UV0.x) * smoothstep(0.98, 0.82, UV0.x);

    float wave1 = sin(UV0.x * WaveFrequency + TimeVal * WaveSpeed);
    float wave2 = cos(UV0.x * (WaveFrequency * 1.6) - TimeVal * (WaveSpeed * 1.28)) * 0.42;
    float wave3 = sin(UV0.x * (WaveFrequency * 2.35) + TimeVal * (WaveSpeed * 1.85)) * 0.14;
    float waveOffset = (wave1 + wave2 + wave3) * WaveAmplitude * surfaceMask * edgeFade;

    float tiltRad = radians(-TiltAngle);
    float2 upDir = float2(-sin(tiltRad), cos(tiltRad));

    OutPosition = ObjectPosition + float3(upDir * waveOffset, 0.0);
}

void ComputeLiquidVertex_half(
    half3 ObjectPosition,
    half2 UV0,
    half2 UV1,
    half TimeVal,
    half WaveAmplitude,
    half WaveFrequency,
    half WaveSpeed,
    half TiltAngle,
    out half3 OutPosition)
{
    float3 res;
    ComputeLiquidVertex_float(
        (float3)ObjectPosition,
        (float2)UV0,
        (float2)UV1,
        (float)TimeVal,
        (float)WaveAmplitude,
        (float)WaveFrequency,
        (float)WaveSpeed,
        (float)TiltAngle,
        res);
    OutPosition = (half3)res;
}

void ComputeLiquidFragment_float(
    float4 VertexColor,
    float4 BaseColor,
    float2 UV0,
    float2 UV1,
    float TimeVal,
    float FillPercent,
    float GradientStrength,
    float WaveAmplitude,
    float WaveFrequency,
    float WaveSpeed,
    float EdgeHighlight,
    float RefractionStrength,
    float GlossIntensity,
    float BubbleIntensity,
    float DepthGlow,
    float Transparency,
    out float3 OutColor,
    out float OutAlpha)
{
    // Preserve rich chroma in Linear space by scaling luminance along hue rather than flat white lifting
    float3 col = max(VertexColor.rgb * BaseColor.rgb, float3(0.002, 0.002, 0.002));
    float3 colDeep = col * 0.56;
    float3 colMid = col * 0.96;
    float3 colBright = col * 1.32 + pow(col, 0.85) * 0.08;

    // 1. Layer gradient (deep rich lower body -> vibrant middle -> bright upper band)
    float gradT = saturate(UV1.y);
    float3 gradCol = lerp(colDeep, colMid, smoothstep(0.0, 0.55, gradT));
    gradCol = lerp(gradCol, colBright, smoothstep(0.50, 1.0, gradT) * 0.42);
    float3 shaded = lerp(colMid, gradCol, saturate(GradientStrength));

    // Cylindrical glass shading across width
    float xSigned = UV0.x * 2.0 - 1.0;
    float radialX = abs(xSigned);
    float wallFold = smoothstep(0.56, 0.96, radialX);
    shaded = lerp(shaded, shaded * 0.78, wallFold * 0.42);

    // UV1.x >= 0.15 covers 100% of the top slice; [0.35..1.00] is the fixed-height meniscus zone
    float topSliceMask = step(0.15, UV1.x);
    float lowerLayerMask = 1.0 - topSliceMask;

    // Crisp luminous separation line at the top boundary of buried lower layers
    float seamBand = smoothstep(0.91, 0.995, UV1.y) * lowerLayerMask;
    shaded = lerp(shaded, lerp(colBright * 1.15, float3(1.0, 1.0, 1.0), 0.18), seamBand * 0.45);

    // 2. Subtle internal refraction waves + concentrated rounded-bottom depth glow
    float caustic1 = sin(UV0.x * 7.2 + UV0.y * 5.8 - TimeVal * 1.45) * 0.5 + 0.5;
    float caustic2 = cos(UV0.x * 4.5 - UV0.y * 8.2 + TimeVal * 1.05) * 0.5 + 0.5;
    float caustic = pow(caustic1 * caustic2, 1.75);
    shaded += col * caustic * RefractionStrength * 0.28;

    float fillPresent = smoothstep(0.0, 0.12, FillPercent);
    float bottomCore = exp(-pow(length(float2(xSigned * 1.05, UV0.y * 2.8 - 0.16)), 2.0) * 1.45);
    float bottomRimBounce = exp(-pow((UV0.y - 0.04) / 0.045, 2.0)) * (1.0 - pow(radialX, 2.2));
    shaded += colBright * (bottomCore * 0.34 + bottomRimBounce * 0.28) * DepthGlow * fillPresent;

    // 3. Vibrant inner-glass wall edge glow
    float edgeFresnel = pow(saturate(radialX), 3.6);
    float3 rimColor = lerp(colBright * 1.25, float3(0.92, 0.98, 1.0), 0.22);
    shaded = lerp(shaded, rimColor, saturate(edgeFresnel * EdgeHighlight * 0.60));

    // 4. Smooth 2.5D elliptical top meniscus oval & animated surface shimmer using fixed physical meniscusT
    float meniscusT = saturate((UV1.x - 0.35) / 0.65);
    float arcDip = (1.0 - xSigned * xSigned) * 0.24;
    float wavePhase = sin(UV0.x * WaveFrequency + TimeVal * WaveSpeed);
    float ovalMask = smoothstep(0.62 - arcDip, 0.78 - arcDip, meniscusT) * topSliceMask;
    float frontLipLine = exp(-pow((meniscusT - (0.68 - arcDip)) / 0.065, 2.0)) * topSliceMask;
    float backCrestLine = smoothstep(0.90, 1.0, meniscusT) * topSliceMask;

    float3 surfaceTopFill = lerp(col * 1.20, colBright * 1.10 + float3(0.06, 0.06, 0.08), 0.35 + 0.10 * wavePhase);
    shaded = lerp(shaded, surfaceTopFill, ovalMask * (0.58 + GlossIntensity * 0.16));

    float3 lipColor = lerp(colBright * 1.25, float3(1.0, 1.0, 1.0), 0.56 + 0.14 * wavePhase);
    float lipMask = saturate(frontLipLine * 0.78 + backCrestLine * 0.62);
    shaded = lerp(shaded, lipColor, lipMask * (0.44 + GlossIntensity * 0.26));

    // 5. Crisp 3D spherical bubbles inside liquid interior
    float bubbleInteriorMask = smoothstep(0.07, 0.22, UV0.x) * smoothstep(0.93, 0.78, UV0.x) * (1.0 - ovalMask * 0.85);
    float3 b1 = SortIt_BubbleLayer3D(UV0, TimeVal, 2.5, 0.14, 0.24);
    float3 b2 = SortIt_BubbleLayer3D(UV0 + float2(0.41, 0.23), TimeVal, 3.8, 0.22, 0.19);
    float3 bubbles = saturate((b1 + b2 * 0.85) * BubbleIntensity * bubbleInteriorMask);

    shaded *= (1.0 - bubbles.x * 0.50);
    shaded += lerp(colBright, float3(1.0, 1.0, 1.0), 0.30) * bubbles.y * 0.42;
    shaded = lerp(shaded, float3(1.0, 1.0, 1.0), bubbles.z * 0.88);

    // 6. Sleek glossy left specular highlight stripe + right rim glint
    float streakCurveX = 0.20 + (1.0 - smoothstep(0.0, 0.22, UV0.y)) * 0.08;
    float leftStreak = exp(-pow((UV0.x - streakCurveX) / 0.044, 2.0))
                     * smoothstep(0.05, 0.20, UV0.y)
                     * (1.0 - ovalMask * 0.75);
    float thinLeftPin = exp(-pow((UV0.x - 0.115) / 0.015, 2.0))
                      * smoothstep(0.08, 0.22, UV0.y)
                      * (1.0 - ovalMask * 0.75);
    float rightRimStreak = exp(-pow((UV0.x - 0.885) / 0.018, 2.0))
                         * smoothstep(0.08, 0.22, UV0.y);

    float glossMask = saturate((leftStreak * 0.42 + thinLeftPin * 0.48 + rightRimStreak * 0.24) * GlossIntensity);
    shaded = lerp(shaded, lerp(colBright, float3(1.0, 1.0, 1.0), 0.72), glossMask * 0.50);

    OutColor = saturate(shaded);

    float baseAlpha = saturate(Transparency * VertexColor.a * BaseColor.a);
    OutAlpha = saturate(baseAlpha + edgeFresnel * 0.06 + lipMask * 0.07 + bubbles.z * 0.05);
}

void ComputeLiquidFragment_half(
    half4 VertexColor,
    half4 BaseColor,
    half2 UV0,
    half2 UV1,
    half TimeVal,
    half FillPercent,
    half GradientStrength,
    half WaveAmplitude,
    half WaveFrequency,
    half WaveSpeed,
    half EdgeHighlight,
    half RefractionStrength,
    half GlossIntensity,
    half BubbleIntensity,
    half DepthGlow,
    half Transparency,
    out half3 OutColor,
    out half OutAlpha)
{
    float3 outC;
    float outA;
    ComputeLiquidFragment_float(
        (float4)VertexColor,
        (float4)BaseColor,
        (float2)UV0,
        (float2)UV1,
        (float)TimeVal,
        (float)FillPercent,
        (float)GradientStrength,
        (float)WaveAmplitude,
        (float)WaveFrequency,
        (float)WaveSpeed,
        (float)EdgeHighlight,
        (float)RefractionStrength,
        (float)GlossIntensity,
        (float)BubbleIntensity,
        (float)DepthGlow,
        (float)Transparency,
        outC,
        outA);
    OutColor = (half3)outC;
    OutAlpha = (half)outA;
}

#endif
