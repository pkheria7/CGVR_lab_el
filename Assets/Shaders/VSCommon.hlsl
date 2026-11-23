#ifndef VS_COMMON_INCLUDED
#define VS_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// ---------------------------------------------------------------------------------------------
// Globals driven from C# (CutawayController, AtmosphereController, LavaFlowView)
// ---------------------------------------------------------------------------------------------
float4 _VS_ClipPlane;      // xyz = plane normal, w = offset. Fragments with dot(n,p)+w > 0 are discarded.
float4 _VS_ClipCenter;     // xz = centre of the cut region, w = radius (cut is limited to this cylinder)
float  _VS_AshGlobal;      // 0..1 ash blanket on ground / roads / props
float4 _VS_LavaPts[16];    // xy = lava path xz, z = cumulative length
float  _VS_LavaCount;
float  _VS_LavaFront;
float  _VS_LavaHalfWidth;
float  _VS_Heat;           // 0..1 eruption heat (crater glow, cap glow)

// ---------------------------------------------------------------------------------------------
// Noise
// ---------------------------------------------------------------------------------------------
float VS_Hash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float2 VS_Hash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

float VS_ValueNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * (3.0 - 2.0 * f);
    float n000 = VS_Hash31(i);
    float n100 = VS_Hash31(i + float3(1, 0, 0));
    float n010 = VS_Hash31(i + float3(0, 1, 0));
    float n110 = VS_Hash31(i + float3(1, 1, 0));
    float n001 = VS_Hash31(i + float3(0, 0, 1));
    float n101 = VS_Hash31(i + float3(1, 0, 1));
    float n011 = VS_Hash31(i + float3(0, 1, 1));
    float n111 = VS_Hash31(i + float3(1, 1, 1));
    return lerp(lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y),
                lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y), u.z);
}

float VS_Fbm(float3 p, int octaves)
{
    float v = 0.0, a = 0.5;
    [unroll(5)]
    for (int i = 0; i < octaves; i++)
    {
        v += a * VS_ValueNoise(p);
        p = p * 2.03 + float3(17.1, 9.2, 3.7);
        a *= 0.5;
    }
    return v;
}

// Voronoi edge distance (F2 - F1) for procedural cracks
float VS_VoronoiEdge(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float f1 = 8.0, f2 = 8.0;
    [unroll]
    for (int y = -1; y <= 1; y++)
    [unroll]
    for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        float2 o = VS_Hash22(i + g);
        float d = length(g + o - f);
        if (d < f1) { f2 = f1; f1 = d; } else if (d < f2) { f2 = d; }
    }
    return f2 - f1;
}

// Triplanar blend of a 2-D procedural function (here: fbm on each projected plane)
float VS_TriplanarFbm(float3 posWS, float3 nWS, float scale, int octaves)
{
    float3 w = pow(abs(nWS), 4.0);
    w /= (w.x + w.y + w.z + 1e-5);
    float x = VS_Fbm(float3(posWS.zy * scale, 1.7), octaves);
    float y = VS_Fbm(float3(posWS.xz * scale, 5.3), octaves);
    float z = VS_Fbm(float3(posWS.xy * scale, 9.1), octaves);
    return x * w.x + y * w.y + z * w.z;
}

// ---------------------------------------------------------------------------------------------
// Cutaway clip plane + capped cross-section
// ---------------------------------------------------------------------------------------------
bool VS_IsClipped(float3 posWS)
{
#if defined(_VS_CUTAWAY)
    float2 d = posWS.xz - _VS_ClipCenter.xz;
    if (dot(d, d) > _VS_ClipCenter.w * _VS_ClipCenter.w) return false;
    return dot(_VS_ClipPlane.xyz, posWS) + _VS_ClipPlane.w > 0.0;
#else
    return false;
#endif
}

#define VS_APPLY_CLIP(posWS) if (VS_IsClipped(posWS)) discard;

// Reconstruct the point on the cut plane that this (back-face) fragment is seen through.
float3 VS_CutSurfacePoint(float3 posWS)
{
    float3 ro = _WorldSpaceCameraPos;
    float3 rd = posWS - ro;
    float denom = dot(_VS_ClipPlane.xyz, rd);
    if (abs(denom) < 1e-4) return posWS;
    float t = -(dot(_VS_ClipPlane.xyz, ro) + _VS_ClipPlane.w) / denom;
    return (t > 0.0 && t < 1.0) ? ro + rd * t : posWS;
}

// Geological cross-section colour: strata bands, darker with depth, glowing near the magma system.
half3 VS_CapColor(float3 posWS)
{
    float3 p = VS_CutSurfacePoint(posWS);
    float n = VS_Fbm(float3(p.xz * 0.015, p.y * 0.03), 3);
    float warp = VS_Fbm(float3(p.xz * 0.006, 4.0), 2) * 18.0;
    float band = frac((p.y + warp) / 11.0 + n * 0.9);
    half3 ochre  = half3(0.55, 0.38, 0.22);
    half3 brown  = half3(0.34, 0.22, 0.14);
    half3 basalt = half3(0.13, 0.11, 0.11);
    half3 tuff   = half3(0.62, 0.55, 0.45);
    half3 col = lerp(brown, ochre, smoothstep(0.15, 0.55, band));
    col = lerp(col, tuff, smoothstep(0.62, 0.7, band) * (1.0 - smoothstep(0.74, 0.8, band)));
    col = lerp(col, basalt, smoothstep(0.86, 0.94, band));
    col *= 0.8 + 0.4 * VS_ValueNoise(p * 0.35);
    col *= lerp(0.45, 1.0, saturate((p.y + 200.0) / 360.0));          // deeper = darker
    // proximity to chamber / conduit -> baked-rock heat glow
    float rAxis = length(p.xz);
    float chamber = length((p - float3(0, -80, 0)) / float3(70, 35, 70));
    float heat = saturate(1.0 - (chamber - 1.0) * 2.0) + saturate(1.0 - (rAxis - 8.0) / 26.0) * step(-50.0, p.y) * step(p.y, 170.0);
    col = lerp(col, col * half3(1.4, 0.75, 0.5), saturate(heat));
    col += half3(1.0, 0.32, 0.06) * heat * heat * (0.35 + 0.65 * _VS_Heat) * 0.9;
    return col;
}

// Distance (xz) to the part of the lava path the flow has already covered.
float VS_LavaDistance(float2 p)
{
    float best = 1e5;
    int n = (int)_VS_LavaCount;
    [loop]
    for (int k = 1; k < 16; k++)
    {
        if (k >= n) break;
        float4 a = _VS_LavaPts[k - 1];
        float4 b = _VS_LavaPts[k];
        if (a.z >= _VS_LavaFront) break;
        float2 bb = b.xy;
        if (b.z > _VS_LavaFront) bb = lerp(a.xy, b.xy, (_VS_LavaFront - a.z) / max(b.z - a.z, 1e-3));
        float2 ab = bb - a.xy;
        float t = saturate(dot(p - a.xy, ab) / max(dot(ab, ab), 1e-4));
        best = min(best, length(p - (a.xy + ab * t)));
    }
    return best;
}

// ---------------------------------------------------------------------------------------------
// Lighting (Blinn-Phong style on top of URP's main light, shadows, SH ambient and additional lights)
// ---------------------------------------------------------------------------------------------
half3 VS_Lighting(float3 posWS, half3 nWS, half3 albedo, float4 posCS, half specStrength, half gloss)
{
    float4 shadowCoord = TransformWorldToShadowCoord(posWS);
    Light mainLight = GetMainLight(shadowCoord);
    half ndl = saturate(dot(nWS, mainLight.direction));
    half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(posWS));
    half3 h = SafeNormalize(mainLight.direction + viewDir);
    half spec = pow(saturate(dot(nWS, h)), gloss) * specStrength;
    half atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
    half3 col = albedo * (mainLight.color * ndl * atten + SampleSH(nWS)) + mainLight.color * spec * atten;

#if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
    uint pixelLightCount = GetAdditionalLightsCount();
    InputData inputData = (InputData)0;
    inputData.positionWS = posWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(posCS);
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light l = GetAdditionalLight(lightIndex, posWS);
        col += albedo * l.color * l.distanceAttenuation * saturate(dot(nWS, l.direction));
    LIGHT_LOOP_END
#endif
    return col;
}

// Shadow caster helper
float3 _LightDirection;
float3 _LightPosition;
float4 VS_ShadowPositionCS(float3 posWS, float3 nWS)
{
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirectionWS = normalize(_LightPosition - posWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDirectionWS));
    positionCS = ApplyShadowClamping(positionCS);
    return positionCS;
}

#endif
